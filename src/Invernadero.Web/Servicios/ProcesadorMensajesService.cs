using System.Threading.Channels;
using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Mqtt;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Toma los mensajes de la cola interna, uno por uno, y los procesa (ESPECIFICACION_TECNICA.md §5.2):
/// - Lectura: valida, guarda y actualiza la caché (RF-14, RF-15, RF-16, RN-04, RN-23).
/// - Estado: guarda los cambios de los actuadores y los periodos de riego (RF-17).
/// Un mensaje con error nunca detiene el servicio (RNF-15).
/// Cada cambio se envía al navegador en tiempo real (RF-21).
/// En fases siguientes aquí se agregan las reglas (Fase 4) y las alertas (Fase 5).
/// </summary>
public class ProcesadorMensajesService(
    Channel<MensajeEntrante> cola,
    IServiceScopeFactory scopeFactory,
    EstadoZonasCache cache,
    INotificadorTiempoReal notificador,
    IOptions<OpcionesMqtt> opcionesMqtt,
    ILogger<ProcesadorMensajesService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var mensaje in cola.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await ProcesarAsync(mensaje, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Error inesperado al procesar un mensaje de {Topic}. Se continúa con el siguiente.", mensaje.Topic);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
    }

    /// <summary>Procesa un mensaje. Es público para poder probarlo sin la cola.</summary>
    public async Task ProcesarAsync(MensajeEntrante mensaje, CancellationToken ct = default)
    {
        if (!Topics.IntentarLeer(mensaje.Topic, opcionesMqtt.Value.PrefijoTopics, out var dispositivoId, out var tipo))
        {
            logger.LogWarning("Mensaje descartado: topic desconocido '{Topic}'.", mensaje.Topic);
            return;
        }

        switch (tipo)
        {
            case TipoTopic.Lecturas:
                await ProcesarLecturaAsync(dispositivoId, mensaje, ct);
                break;
            case TipoTopic.Estado:
                await ProcesarEstadoAsync(dispositivoId, mensaje, ct);
                break;
            default:
                // La web no se suscribe a comandos; si llegara uno, se ignora.
                break;
        }
    }

    private async Task ProcesarLecturaAsync(string dispositivoId, MensajeEntrante mensaje, CancellationToken ct)
    {
        var resultado = ValidadorLecturas.ValidarLectura(dispositivoId, mensaje.Payload, cache.BuscarZonaActivaPorDispositivo);
        if (!resultado.EsValida)
        {
            logger.LogWarning("Lectura descartada de {Dispositivo}: {Motivo}", dispositivoId, resultado.Motivo);
            return;
        }

        var datos = resultado.Mensaje!;
        var lectura = new Lectura
        {
            ZonaId = resultado.ZonaId,
            DispositivoId = dispositivoId,
            FechaUtc = mensaje.RecibidoUtc,
            Temperatura = datos.Temperatura,
            HumedadAire = datos.HumedadAire,
            HumedadSuelo = datos.HumedadSuelo,
            Luz = datos.Luz
        };

        // Un scope (y un DbContext) por mensaje: el servicio es singleton y el DbContext no.
        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            db.Lecturas.Add(lectura);
            await db.SaveChangesAsync(ct);
        }

        var lecturaActual = new LecturaActual(
            lectura.FechaUtc, lectura.Temperatura, lectura.HumedadAire, lectura.HumedadSuelo, lectura.Luz);
        var conexionAnterior = cache.RegistrarLectura(resultado.ZonaId, lecturaActual);
        var zona = cache.ObtenerInstantanea(resultado.ZonaId);

        if (zona is not null)
        {
            // Al navegador: valores nuevos y si están fuera del rango del perfil (RF-21, RF-22).
            await notificador.LecturaAsync(zona.ZonaId, lecturaActual, ClasificadorRangos.Clasificar(zona.Perfil, lecturaActual), ct);

            // Si la zona no estaba En línea, ahora lo está (RN-19).
            if (conexionAnterior is not EstadoConexion.EnLinea)
            {
                await notificador.EstadoZonaAsync(zona.ZonaId, EstadoConexion.EnLinea, zona.Modo, ct);
            }

            if (conexionAnterior == EstadoConexion.Desconectada)
            {
                using var scope = scopeFactory.CreateScope();
                var eventos = scope.ServiceProvider.GetRequiredService<ServicioEventos>();
                await eventos.RegistrarAsync(TipoEvento.Conexion, $"{zona.Nombre} volvió a estar en línea.", zonaId: zona.ZonaId, ct: ct);
                logger.LogInformation("{Zona} volvió a estar en línea.", zona.Nombre);
            }
        }

        logger.LogDebug("Lectura guardada de {Dispositivo}: T={Temperatura} HA={HumedadAire} HS={HumedadSuelo} L={Luz}",
            dispositivoId, lectura.Temperatura, lectura.HumedadAire, lectura.HumedadSuelo, lectura.Luz);
    }

    private async Task ProcesarEstadoAsync(string dispositivoId, MensajeEntrante mensaje, CancellationToken ct)
    {
        var resultado = ValidadorLecturas.ValidarEstado(dispositivoId, mensaje.Payload, cache.BuscarZonaActivaPorDispositivo);
        if (!resultado.EsValida)
        {
            logger.LogWarning("Estado descartado de {Dispositivo}: {Motivo}", dispositivoId, resultado.Motivo);
            return;
        }

        var estado = resultado.Mensaje!;
        var zonaId = resultado.ZonaId;
        var ahoraUtc = mensaje.RecibidoUtc;

        // Solo interesan los actuadores cuyo valor cambió respecto al último confirmado.
        var cambios = new[]
            {
                (Tipo: TipoActuador.Riego, Encendido: estado.Riego),
                (Tipo: TipoActuador.Ventilacion, Encendido: estado.Ventilacion),
                (Tipo: TipoActuador.Iluminacion, Encendido: estado.Iluminacion)
            }
            .Where(c => cache.EstaEncendido(zonaId, c.Tipo) != c.Encendido)
            .ToList();

        if (cambios.Count == 0)
        {
            return;
        }

        using (var scope = scopeFactory.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();

            foreach (var (tipoActuador, encendido) in cambios)
            {
                var actuador = await db.Actuadores.SingleAsync(a => a.ZonaId == zonaId && a.Tipo == tipoActuador, ct);
                actuador.Encendido = encendido;
                actuador.UltimoCambioUtc = ahoraUtc;

                if (tipoActuador == TipoActuador.Riego)
                {
                    await RegistrarPeriodoRiegoAsync(db, zonaId, encendido, ahoraUtc, ct);
                }
            }

            await db.SaveChangesAsync(ct);
        }

        // La caché se actualiza después de guardar, para que refleje lo que está en la BD.
        foreach (var (tipoActuador, encendido) in cambios)
        {
            cache.ActualizarActuador(zonaId, tipoActuador, encendido, ahoraUtc);
            await notificador.ActuadorAsync(zonaId, tipoActuador, encendido, pendiente: false, ct);
            logger.LogInformation("{Dispositivo} confirmó {Actuador} {Estado}.",
                dispositivoId, tipoActuador, encendido ? "ENCENDIDO" : "APAGADO");
        }
    }

    /// <summary>Abre un periodo de riego al encender y lo cierra al apagar (RF-44, RF-45).</summary>
    private static async Task RegistrarPeriodoRiegoAsync(
        InvernaderoDbContext db, int zonaId, bool encendido, DateTime ahoraUtc, CancellationToken ct)
    {
        if (encendido)
        {
            // Hasta la Fase 4 no hay comandos propios, así que el origen se toma como Manual.
            db.PeriodosRiego.Add(new PeriodoRiego { ZonaId = zonaId, InicioUtc = ahoraUtc, Origen = OrigenAccion.Manual });
            return;
        }

        var abierto = await db.PeriodosRiego
            .Where(p => p.ZonaId == zonaId && p.FinUtc == null)
            .OrderByDescending(p => p.InicioUtc)
            .FirstOrDefaultAsync(ct);

        if (abierto is not null)
        {
            abierto.FinUtc = ahoraUtc;
        }
    }
}
