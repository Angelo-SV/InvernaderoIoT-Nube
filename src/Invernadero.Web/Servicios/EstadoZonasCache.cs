using System.Collections.Concurrent;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>Copia en memoria del perfil de cultivo de una zona.</summary>
public record PerfilZona(
    string Nombre,
    double TempMin, double TempMax,
    double HumAireMin, double HumAireMax,
    double HumSueloMin, double HumSueloMax,
    double LuzMin, double LuzMax,
    int DuracionRiegoMin, int EsperaRiegoMin)
{
    public static PerfilZona Desde(PerfilCultivo p) => new(
        p.Nombre, p.TempMin, p.TempMax, p.HumAireMin, p.HumAireMax,
        p.HumSueloMin, p.HumSueloMax, p.LuzMin, p.LuzMax, p.DuracionRiegoMin, p.EsperaRiegoMin);
}

/// <summary>Última lectura válida recibida de una zona.</summary>
public record LecturaActual(DateTime FechaUtc, double Temperatura, double HumedadAire, double HumedadSuelo, double Luz);

/// <summary>Estado confirmado de un actuador.</summary>
public record EstadoActuador(TipoActuador Tipo, bool Encendido, DateTime? EncendidoDesdeUtc);

/// <summary>Foto inmutable del estado de una zona, para mostrar en la UI sin riesgo de hilos.</summary>
public record InstantaneaZona(
    int ZonaId,
    string Nombre,
    string DispositivoId,
    ModoZona Modo,
    PerfilZona Perfil,
    EstadoConexion Conexion,
    LecturaActual? UltimaLectura,
    IReadOnlyList<EstadoActuador> Actuadores,
    DateTime? UltimoFinRiegoUtc);

/// <summary>
/// Estado vivo de cada zona activa, en memoria, para no consultar la base de datos en cada lectura
/// (ESPECIFICACION_TECNICA.md §5.1). Se inicializa desde la BD al arrancar.
/// Es seguro para hilos: cada zona tiene su propio candado.
/// En fases siguientes se agregan los comandos pendientes (Fase 4) y la recarga al editar (Fase 2).
/// </summary>
public class EstadoZonasCache
{
    // Estado mutable de una zona. Solo se modifica dentro de lock(zona.Candado).
    private sealed class EstadoZona
    {
        public object Candado { get; } = new();
        public required int ZonaId { get; init; }
        public required string Nombre { get; set; }
        public required string DispositivoId { get; set; }
        public required ModoZona Modo { get; set; }
        public required PerfilZona Perfil { get; set; }
        public EstadoConexion Conexion { get; set; } = EstadoConexion.SinDatos;
        public LecturaActual? UltimaLectura { get; set; }
        public DateTime? UltimoFinRiegoUtc { get; set; }
        public Dictionary<TipoActuador, EstadoActuador> Actuadores { get; } = [];
    }

    private readonly ConcurrentDictionary<int, EstadoZona> _zonas = new();
    private readonly ConcurrentDictionary<string, int> _zonaPorDispositivo = new();

    /// <summary>Carga las zonas activas, sus perfiles y el último estado de sus actuadores.</summary>
    public async Task InicializarAsync(InvernaderoDbContext db, CancellationToken ct = default)
    {
        var zonas = await db.Zonas
            .AsNoTracking()
            .Include(z => z.PerfilCultivo)
            .Include(z => z.Actuadores)
            .Where(z => z.Activa)
            .ToListAsync(ct);

        // Para el riego: el periodo abierto indica desde cuándo está encendido,
        // y el último periodo cerrado indica cuándo terminó el último riego (RN-07).
        var periodosAbiertos = await db.PeriodosRiego.AsNoTracking()
            .Where(p => p.FinUtc == null)
            .GroupBy(p => p.ZonaId)
            .Select(g => new { ZonaId = g.Key, InicioUtc = g.Max(p => p.InicioUtc) })
            .ToDictionaryAsync(x => x.ZonaId, x => x.InicioUtc, ct);

        var ultimosFines = await db.PeriodosRiego.AsNoTracking()
            .Where(p => p.FinUtc != null)
            .GroupBy(p => p.ZonaId)
            .Select(g => new { ZonaId = g.Key, FinUtc = g.Max(p => p.FinUtc) })
            .ToDictionaryAsync(x => x.ZonaId, x => x.FinUtc, ct);

        _zonas.Clear();
        _zonaPorDispositivo.Clear();

        foreach (var zona in zonas)
        {
            var estado = new EstadoZona
            {
                ZonaId = zona.Id,
                Nombre = zona.Nombre,
                DispositivoId = zona.DispositivoId,
                Modo = zona.Modo,
                Perfil = PerfilZona.Desde(zona.PerfilCultivo!),
                UltimoFinRiegoUtc = ultimosFines.GetValueOrDefault(zona.Id)
            };

            foreach (var actuador in zona.Actuadores)
            {
                DateTime? desde = null;
                if (actuador.Encendido)
                {
                    desde = actuador.Tipo == TipoActuador.Riego && periodosAbiertos.TryGetValue(zona.Id, out var inicio)
                        ? inicio
                        : actuador.UltimoCambioUtc;
                }
                estado.Actuadores[actuador.Tipo] = new EstadoActuador(actuador.Tipo, actuador.Encendido, desde);
            }

            _zonas[zona.Id] = estado;
            _zonaPorDispositivo[zona.DispositivoId] = zona.Id;
        }
    }

    /// <summary>Id de la zona activa que usa ese dispositivo, o null si no hay (RF-08, RF-16).</summary>
    public int? BuscarZonaActivaPorDispositivo(string dispositivoId)
    {
        return _zonaPorDispositivo.TryGetValue(dispositivoId, out var zonaId) ? zonaId : null;
    }

    /// <summary>Guarda la última lectura. La zona queda En línea.</summary>
    public void RegistrarLectura(int zonaId, LecturaActual lectura)
    {
        if (!_zonas.TryGetValue(zonaId, out var zona))
        {
            return;
        }

        lock (zona.Candado)
        {
            zona.UltimaLectura = lectura;
            zona.Conexion = EstadoConexion.EnLinea;
        }
    }

    /// <summary>Último estado confirmado de un actuador.</summary>
    public bool EstaEncendido(int zonaId, TipoActuador tipo)
    {
        if (!_zonas.TryGetValue(zonaId, out var zona))
        {
            return false;
        }

        lock (zona.Candado)
        {
            return zona.Actuadores.TryGetValue(tipo, out var actuador) && actuador.Encendido;
        }
    }

    /// <summary>Registra un cambio de estado confirmado por el dispositivo (RF-17).</summary>
    public void ActualizarActuador(int zonaId, TipoActuador tipo, bool encendido, DateTime fechaUtc)
    {
        if (!_zonas.TryGetValue(zonaId, out var zona))
        {
            return;
        }

        lock (zona.Candado)
        {
            zona.Actuadores[tipo] = new EstadoActuador(tipo, encendido, encendido ? fechaUtc : null);

            // Se anota cuándo terminó el último riego, para el tiempo de espera (RN-07).
            if (tipo == TipoActuador.Riego && !encendido)
            {
                zona.UltimoFinRiegoUtc = fechaUtc;
            }
        }
    }

    /// <summary>Foto del estado de todas las zonas activas, ordenadas por Id.</summary>
    public IReadOnlyList<InstantaneaZona> ObtenerInstantaneas()
    {
        var resultado = new List<InstantaneaZona>();
        foreach (var zona in _zonas.Values.OrderBy(z => z.ZonaId))
        {
            lock (zona.Candado)
            {
                resultado.Add(new InstantaneaZona(
                    zona.ZonaId, zona.Nombre, zona.DispositivoId, zona.Modo, zona.Perfil, zona.Conexion,
                    zona.UltimaLectura,
                    zona.Actuadores.Values.OrderBy(a => a.Tipo).ToList(),
                    zona.UltimoFinRiegoUtc));
            }
        }
        return resultado;
    }
}
