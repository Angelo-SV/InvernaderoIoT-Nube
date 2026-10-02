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
/// - Zona en modo Automático: evalúa las reglas con cada lectura y envía los comandos (RF-32).
/// - Alertas por valores fuera de rango, en cualquier modo (RF-36, RN-11), y cierre automático
///   de la alerta de desconexión al volver la conexión (RN-19).
/// Cada cambio se envía al navegador en tiempo real (RF-21).
/// </summary>
public class ProcesadorMensajesService(
    Channel<MensajeEntrante> cola,
    IServiceScopeFactory scopeFactory,
    EstadoZonasCache cache,
    INotificadorTiempoReal notificador,
    HoraCostaRica hora,
    IOptions<OpcionesReglas> opcionesReglas,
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

            var horaLocal = TimeOnly.FromDateTime(hora.DesdeUtc(mensaje.RecibidoUtc));
            var alertasEvaluadas = EvaluadorAlertas.Evaluar(zona.Perfil, lecturaActual, opcionesReglas.Value, horaLocal);

            if (conexionAnterior == EstadoConexion.Desconectada || alertasEvaluadas.Count > 0)
            {
                using var scope = scopeFactory.CreateScope();
                var alertas = scope.ServiceProvider.GetRequiredService<ServicioAlertas>();

                if (conexionAnterior == EstadoConexion.Desconectada)
                {
                    // Volvió la conexión: evento y cierre automático de la alerta de desconexión (RN-19).
                    var eventos = scope.ServiceProvider.GetRequiredService<ServicioEventos>();
                    await eventos.RegistrarAsync(TipoEvento.Conexion, $"{zona.Nombre} volvió a estar en línea.", zonaId: zona.ZonaId, ct: ct);
                    await alertas.CerrarDesconexionAsync(zona.ZonaId, ct);
                    await ReabrirPeriodoRiegoSiSigueEncendidoAsync(scope.ServiceProvider, zona, mensaje.RecibidoUtc, ct);
                    logger.LogInformation("{Zona} volvió a estar en línea.", zona.Nombre);
                }

                // Alertas por valores fuera de rango (RF-36). Se evalúan siempre, también en modo Manual (RN-11).
                await alertas.RegistrarFueraDeRangoAsync(zona.ZonaId, zona.Nombre, alertasEvaluadas, ct);
            }

            // Reglas automáticas (RF-32). En modo Manual el motor no decide nada (RN-11);
            // al volver a Automático, actúa con esta misma siguiente lectura (RN-12).
            await EvaluarReglasAsync(zona.ZonaId, mensaje.RecibidoUtc, ct);
        }

        logger.LogDebug("Lectura guardada de {Dispositivo}: T={Temperatura} HA={HumedadAire} HS={HumedadSuelo} L={Luz}",
            dispositivoId, lectura.Temperatura, lectura.HumedadAire, lectura.HumedadSuelo, lectura.Luz);
    }

    /// <summary>
    /// Al desconectarse, el supervisor cierra el periodo de riego abierto. Si al volver la conexión
    /// el riego sigue encendido, se abre un periodo nuevo desde ahora con el mismo origen (RF-44, RF-45).
    /// </summary>
    private static async Task ReabrirPeriodoRiegoSiSigueEncendidoAsync(
        IServiceProvider servicios, InstantaneaZona zona, DateTime ahoraUtc, CancellationToken ct)
    {
        var riego = zona.Actuador(TipoActuador.Riego);
        if (!riego.Encendido)
        {
            return;
        }

        var db = servicios.GetRequiredService<InvernaderoDbContext>();
        var hayAbierto = await db.PeriodosRiego.AnyAsync(p => p.ZonaId == zona.ZonaId && p.FinUtc == null, ct);
        if (!hayAbierto)
        {
            db.PeriodosRiego.Add(new PeriodoRiego
            {
                ZonaId = zona.ZonaId,
                InicioUtc = ahoraUtc,
                Origen = riego.OrigenEncendido ?? OrigenAccion.Manual
            });
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Ejecuta el motor de reglas con el estado actual de la zona y envía cada decisión
    /// como comando automático, con su regla y valor para la bitácora (RN-05, RN-06).
    /// </summary>
    private async Task EvaluarReglasAsync(int zonaId, DateTime ahoraUtc, CancellationToken ct)
    {
        var zona = cache.ObtenerInstantanea(zonaId);
        if (zona?.UltimaLectura is null || zona.Modo != ModoZona.Automatico)
        {
            return;
        }

        var entrada = new EntradaReglas(
            zona.Modo,
            zona.Perfil,
            zona.UltimaLectura,
            zona.Actuadores.ToDictionary(a => a.Tipo, a => new EstadoActuadorReglas(a.Encendido, a.EstaPendiente)),
            zona.UltimoFinRiegoUtc,
            ahoraUtc,
            TimeOnly.FromDateTime(hora.DesdeUtc(ahoraUtc)), // la franja de luz es en hora de Costa Rica (N9)
            opcionesReglas.Value);

        var decisiones = MotorReglas.Evaluar(entrada);
        if (decisiones.Count == 0)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var comandos = scope.ServiceProvider.GetRequiredService<ServicioComandos>();
        foreach (var decision in decisiones)
        {
            var resultado = await comandos.EnviarAsync(zonaId, decision.Actuador, decision.Encender, OrigenAccion.Automatica,
                regla: decision.Regla, valor: decision.ValorObservado, motivo: decision.Motivo, ct: ct);
            if (!resultado.Exito)
            {
                logger.LogWarning("La regla {Regla} no pudo actuar en {Zona}: {Error}", decision.Regla, zona.Nombre, resultado.Error);
            }
        }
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

        // 1. Si responde a un comando nuestro, se quita el "Pendiente…" (RF-30).
        var confirmado = estado.ComandoId is null ? null : cache.ConfirmarComando(zonaId, estado.ComandoId);

        // 2. Solo interesan los actuadores cuyo valor cambió respecto al último confirmado.
        var zona = cache.ObtenerInstantanea(zonaId);
        if (zona is null)
        {
            return;
        }

        var cambios = new[]
            {
                (Tipo: TipoActuador.Riego, Encendido: estado.Riego),
                (Tipo: TipoActuador.Ventilacion, Encendido: estado.Ventilacion),
                (Tipo: TipoActuador.Iluminacion, Encendido: estado.Iluminacion)
            }
            .Where(c => zona.Actuador(c.Tipo).Encendido != c.Encendido)
            .Select(c =>
            {
                // Quién lo encendió: el comando confirmado; si el cambio vino de fuera, se trata como manual (RN-14).
                var delComando = confirmado is { } conf && conf.Tipo == c.Tipo && conf.Comando.Encender == c.Encendido;
                return (c.Tipo, c.Encendido,
                    Origen: delComando ? confirmado!.Value.Comando.Origen : OrigenAccion.Manual,
                    Duracion: delComando ? confirmado!.Value.Comando.DuracionObjetivo : null);
            })
            .ToList();

        if (cambios.Count > 0)
        {
            using (var scope = scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();

                foreach (var cambio in cambios)
                {
                    var actuador = await db.Actuadores.SingleAsync(a => a.ZonaId == zonaId && a.Tipo == cambio.Tipo, ct);
                    actuador.Encendido = cambio.Encendido;
                    actuador.UltimoCambioUtc = ahoraUtc;

                    if (cambio.Tipo == TipoActuador.Riego)
                    {
                        await RegistrarPeriodoRiegoAsync(db, zonaId, cambio.Encendido, cambio.Origen, ahoraUtc, ct);
                    }
                }

                await db.SaveChangesAsync(ct);
            }

            // La caché se actualiza después de guardar, para que refleje lo que está en la BD.
            foreach (var cambio in cambios)
            {
                cache.ActualizarActuador(zonaId, cambio.Tipo, cambio.Encendido, ahoraUtc, cambio.Origen, cambio.Duracion);
                logger.LogInformation("{Dispositivo} confirmó {Actuador} {Estado}.",
                    dispositivoId, cambio.Tipo, cambio.Encendido ? "ENCENDIDO" : "APAGADO");
            }
        }

        // 3. Al navegador: cada actuador que cambió o cuyo comando se confirmó (aunque ya estuviera así).
        var tiposANotificar = cambios.Select(c => c.Tipo).ToHashSet();
        if (confirmado is { } c)
        {
            tiposANotificar.Add(c.Tipo);
        }

        var actualizada = cache.ObtenerInstantanea(zonaId);
        foreach (var tipo in tiposANotificar)
        {
            var actuador = actualizada?.Actuador(tipo);
            if (actuador is not null)
            {
                await notificador.ActuadorAsync(zonaId, tipo, actuador.Encendido, actuador.EstaPendiente, ct);
            }
        }
    }

    /// <summary>
    /// Abre un periodo de riego al encender y lo cierra al apagar (RF-44, RF-45).
    /// El periodo guarda quién encendió el riego (manual, automático o programado).
    /// </summary>
    private static async Task RegistrarPeriodoRiegoAsync(
        InvernaderoDbContext db, int zonaId, bool encendido, OrigenAccion origen, DateTime ahoraUtc, CancellationToken ct)
    {
        if (encendido)
        {
            db.PeriodosRiego.Add(new PeriodoRiego { ZonaId = zonaId, InicioUtc = ahoraUtc, Origen = origen });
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
