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
            var periodoAbierto = periodosAbiertos.TryGetValue(zona.Id, out var inicio) ? inicio : (DateTime?)null;
            _zonas[zona.Id] = CrearEstado(zona, periodoAbierto, ultimosFines.GetValueOrDefault(zona.Id));
            _zonaPorDispositivo[zona.DispositivoId] = zona.Id;
        }
    }

    /// <summary>
    /// Vuelve a leer una zona de la BD después de que el Administrador la edita o edita su perfil (HU-06.3).
    /// Si la zona quedó inactiva, sale de la caché y sus lecturas se descartarán (RF-08).
    /// Se conservan la última lectura y el estado de conexión.
    /// </summary>
    public async Task RecargarZonaAsync(InvernaderoDbContext db, int zonaId, CancellationToken ct = default)
    {
        var zona = await db.Zonas
            .AsNoTracking()
            .Include(z => z.PerfilCultivo)
            .Include(z => z.Actuadores)
            .SingleOrDefaultAsync(z => z.Id == zonaId, ct);

        // Zona inexistente o desactivada: se quita de la caché.
        if (zona is null || !zona.Activa)
        {
            if (_zonas.TryRemove(zonaId, out var quitada))
            {
                _zonaPorDispositivo.TryRemove(new KeyValuePair<string, int>(quitada.DispositivoId, zonaId));
            }
            return;
        }

        if (_zonas.TryGetValue(zonaId, out var existente))
        {
            lock (existente.Candado)
            {
                // Si cambió el dispositivo, se deja de aceptar el anterior.
                if (existente.DispositivoId != zona.DispositivoId)
                {
                    _zonaPorDispositivo.TryRemove(new KeyValuePair<string, int>(existente.DispositivoId, zonaId));
                }
                existente.Nombre = zona.Nombre;
                existente.DispositivoId = zona.DispositivoId;
                existente.Modo = zona.Modo;
                existente.Perfil = PerfilZona.Desde(zona.PerfilCultivo!);
            }
        }
        else
        {
            // Zona nueva o reactivada.
            var periodoAbierto = await db.PeriodosRiego.AsNoTracking()
                .Where(p => p.ZonaId == zonaId && p.FinUtc == null)
                .MaxAsync(p => (DateTime?)p.InicioUtc, ct);
            var ultimoFin = await db.PeriodosRiego.AsNoTracking()
                .Where(p => p.ZonaId == zonaId && p.FinUtc != null)
                .MaxAsync(p => p.FinUtc, ct);
            _zonas[zonaId] = CrearEstado(zona, periodoAbierto, ultimoFin);
        }

        _zonaPorDispositivo[zona.DispositivoId] = zonaId;
    }

    private static EstadoZona CrearEstado(Zona zona, DateTime? inicioRiegoAbierto, DateTime? ultimoFinRiego)
    {
        var estado = new EstadoZona
        {
            ZonaId = zona.Id,
            Nombre = zona.Nombre,
            DispositivoId = zona.DispositivoId,
            Modo = zona.Modo,
            Perfil = PerfilZona.Desde(zona.PerfilCultivo!),
            UltimoFinRiegoUtc = ultimoFinRiego
        };

        foreach (var actuador in zona.Actuadores)
        {
            DateTime? desde = null;
            if (actuador.Encendido)
            {
                desde = actuador.Tipo == TipoActuador.Riego && inicioRiegoAbierto is not null
                    ? inicioRiegoAbierto
                    : actuador.UltimoCambioUtc;
            }
            estado.Actuadores[actuador.Tipo] = new EstadoActuador(actuador.Tipo, actuador.Encendido, desde);
        }

        return estado;
    }

    /// <summary>Id de la zona activa que usa ese dispositivo, o null si no hay (RF-08, RF-16).</summary>
    public int? BuscarZonaActivaPorDispositivo(string dispositivoId)
    {
        return _zonaPorDispositivo.TryGetValue(dispositivoId, out var zonaId) ? zonaId : null;
    }

    /// <summary>
    /// Guarda la última lectura. La zona queda En línea (RN-19).
    /// Devuelve la conexión que tenía ANTES (para saber si "volvió" a estar en línea), o null si la zona no está.
    /// </summary>
    public EstadoConexion? RegistrarLectura(int zonaId, LecturaActual lectura)
    {
        if (!_zonas.TryGetValue(zonaId, out var zona))
        {
            return null;
        }

        lock (zona.Candado)
        {
            var anterior = zona.Conexion;
            zona.UltimaLectura = lectura;
            zona.Conexion = EstadoConexion.EnLinea;
            return anterior;
        }
    }

    /// <summary>
    /// Pasa a Desconectada cada zona En línea cuya última lectura tiene MÁS del tiempo límite (RF-18, RN-19).
    /// Devuelve solo las zonas que cambiaron en esta llamada, para avisar una sola vez.
    /// Una zona "Sin datos" (nunca envió lecturas desde que arrancó la web) no se marca (decisión D7).
    /// </summary>
    public IReadOnlyList<InstantaneaZona> MarcarZonasSinLecturas(DateTime ahoraUtc, TimeSpan limite)
    {
        var desconectadas = new List<InstantaneaZona>();
        foreach (var zona in _zonas.Values)
        {
            lock (zona.Candado)
            {
                if (zona.Conexion == EstadoConexion.EnLinea
                    && zona.UltimaLectura is not null
                    && ahoraUtc - zona.UltimaLectura.FechaUtc > limite)
                {
                    zona.Conexion = EstadoConexion.Desconectada;
                    desconectadas.Add(CrearInstantanea(zona));
                }
            }
        }
        return desconectadas;
    }

    /// <summary>Foto del estado de una zona activa, o null si no está en la caché.</summary>
    public InstantaneaZona? ObtenerInstantanea(int zonaId)
    {
        if (!_zonas.TryGetValue(zonaId, out var zona))
        {
            return null;
        }

        lock (zona.Candado)
        {
            return CrearInstantanea(zona);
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
                resultado.Add(CrearInstantanea(zona));
            }
        }
        return resultado;
    }

    // Debe llamarse dentro de lock(zona.Candado).
    private static InstantaneaZona CrearInstantanea(EstadoZona zona) => new(
        zona.ZonaId, zona.Nombre, zona.DispositivoId, zona.Modo, zona.Perfil, zona.Conexion,
        zona.UltimaLectura,
        zona.Actuadores.Values.OrderBy(a => a.Tipo).ToList(),
        zona.UltimoFinRiegoUtc);
}
