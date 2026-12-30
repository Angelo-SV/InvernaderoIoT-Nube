using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Mqtt;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Envía comandos a los actuadores y cambia el modo de las zonas (M5, ESPECIFICACION_TECNICA.md §5.4).
/// Lo usan las páginas (acción manual), el procesador (reglas automáticas) y el supervisor (fin de riego).
/// </summary>
public class ServicioComandos(
    InvernaderoDbContext db,
    EstadoZonasCache cache,
    IPublicadorComandos publicador,
    INotificadorTiempoReal notificador,
    ServicioEventos eventos,
    TimeProvider reloj,
    IOptions<OpcionesReglas> opcionesReglas,
    ILogger<ServicioComandos> logger)
{
    /// <summary>
    /// Envía un comando a un actuador (RF-26, RF-28, RF-29):
    /// 1. Rechaza si la zona no está En línea (HU-10.3) o si ya hay un comando pendiente.
    /// 2. Si el actuador ya está en ese estado, no hace nada (idempotente).
    /// 3. Marca el actuador como Pendiente, publica el comando por MQTT y avisa al navegador.
    /// 4. Registra el evento con el usuario (RN-10) o con la regla y el valor (RN-05).
    /// </summary>
    /// <param name="usuarioId">Quién lo pidió (acciones manuales).</param>
    /// <param name="regla">Regla que lo originó, por ejemplo "RN-07" (acciones automáticas).</param>
    /// <param name="motivo">Explicación legible de la regla, para la bitácora.</param>
    /// <param name="duracionObjetivo">Para el riego programado: cuánto debe durar.</param>
    public async Task<ResultadoOperacion> EnviarAsync(
        int zonaId,
        TipoActuador actuador,
        bool encender,
        OrigenAccion origen,
        int? usuarioId = null,
        string? regla = null,
        double? valor = null,
        string? motivo = null,
        TimeSpan? duracionObjetivo = null,
        CancellationToken ct = default)
    {
        var zona = cache.ObtenerInstantanea(zonaId);
        if (zona is null)
        {
            return ResultadoOperacion.Falla("La zona no existe o está inactiva.");
        }

        var nombreActuador = TextosInterfaz.Actuador(actuador);
        var accion = TextosInterfaz.Accion(encender);
        var comando = new ComandoPendiente(
            Guid.NewGuid().ToString(), encender, reloj.GetUtcNow().UtcDateTime, origen,
            encender && actuador == TipoActuador.Riego ? CalcularDuracionRiego(zona, origen, duracionObjetivo) : null);

        switch (cache.IntentarMarcarPendiente(zonaId, actuador, comando))
        {
            case ResultadoMarcaPendiente.ZonaNoExiste:
                return ResultadoOperacion.Falla("La zona no existe o está inactiva.");
            case ResultadoMarcaPendiente.ZonaSinConexion:
                return ResultadoOperacion.Falla($"{zona.Nombre} no está en línea: no se pueden enviar comandos.");
            case ResultadoMarcaPendiente.YaPendiente:
                return ResultadoOperacion.Falla($"Ya hay un comando pendiente para {nombreActuador} en {zona.Nombre}.");
            case ResultadoMarcaPendiente.SinCambio:
                return ResultadoOperacion.Ok(); // ya estaba así: no hace falta enviar nada
        }

        var publicado = await publicador.PublicarComandoAsync(zona.DispositivoId, new ComandoMensaje
        {
            ComandoId = comando.ComandoId,
            Actuador = ValorMqtt(actuador),
            Accion = encender ? ValoresComando.Encender : ValoresComando.Apagar
        }, ct);

        if (!publicado)
        {
            cache.QuitarPendiente(zonaId, actuador, comando.ComandoId);
            return ResultadoOperacion.Falla("No hay conexión con el broker MQTT: el comando no se envió.");
        }

        // Al navegador: el actuador queda "Pendiente…" hasta que el dispositivo confirme (RF-30).
        await notificador.ActuadorAsync(zonaId, actuador, zona.Actuador(actuador).Encendido, pendiente: true, ct);

        await RegistrarEventoAsync(zona, actuador, accion, origen, usuarioId, regla, valor, motivo, comando, ct);
        logger.LogInformation("Comando {Accion} {Actuador} enviado a {Zona} ({Origen}).", accion, nombreActuador, zona.Nombre, origen);
        return ResultadoOperacion.Ok();
    }

    /// <summary>
    /// Cambia el modo de una zona entre Automático y Manual (RF-27, HU-11).
    /// Se guarda en la BD para que se conserve al reiniciar (HU-11.3). Las reglas se evalúan
    /// con la siguiente lectura (RN-12).
    /// </summary>
    /// <param name="motivo">Explicación para la bitácora cuando el cambio lo hace el Sistema.</param>
    public async Task<ResultadoOperacion> CambiarModoAsync(
        int zonaId, ModoZona modo, int? usuarioId, string? motivo = null, CancellationToken ct = default)
    {
        var zona = await db.Zonas.SingleOrDefaultAsync(z => z.Id == zonaId && z.Activa, ct);
        if (zona is null)
        {
            return ResultadoOperacion.Falla("La zona no existe o está inactiva.");
        }

        if (zona.Modo == modo)
        {
            return ResultadoOperacion.Ok();
        }

        zona.Modo = modo;
        await db.SaveChangesAsync(ct);
        cache.CambiarModo(zonaId, modo);

        var usuario = await NombreUsuarioAsync(usuarioId, ct);
        await eventos.RegistrarAsync(TipoEvento.CambioModo,
            $"{usuario} cambió {zona.Nombre} a modo {TextosInterfaz.Modo(modo)}{(motivo is null ? "" : $": {motivo}")}.", zonaId: zonaId, usuarioId: usuarioId, ct: ct);

        var conexion = cache.ObtenerInstantanea(zonaId)?.Conexion ?? EstadoConexion.SinDatos;
        await notificador.EstadoZonaAsync(zonaId, conexion, modo, ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>
    /// Duración del riego antes de apagarse solo:
    /// automático = duración del perfil (RN-07); manual = máximo configurado (RN-13, RN-14); programado = la indicada.
    /// </summary>
    private TimeSpan CalcularDuracionRiego(InstantaneaZona zona, OrigenAccion origen, TimeSpan? duracionIndicada) => origen switch
    {
        OrigenAccion.Automatica => TimeSpan.FromMinutes(zona.Perfil.DuracionRiegoMin),
        OrigenAccion.Programada when duracionIndicada is not null => duracionIndicada.Value,
        _ => TimeSpan.FromMinutes(opcionesReglas.Value.DuracionMaximaRiegoManualMin)
    };

    private async Task RegistrarEventoAsync(
        InstantaneaZona zona, TipoActuador actuador, string accion, OrigenAccion origen,
        int? usuarioId, string? regla, double? valor, string? motivo, ComandoPendiente comando, CancellationToken ct)
    {
        var nombreActuador = TextosInterfaz.Actuador(actuador).ToUpperInvariant();
        string descripcion;
        TipoEvento tipo;

        switch (origen)
        {
            case OrigenAccion.Automatica:
                tipo = TipoEvento.AccionAutomatica; // RN-05: regla y valor observado
                descripcion = $"Sistema ordenó {accion} {nombreActuador} en {zona.Nombre}: {motivo ?? regla}";
                break;
            case OrigenAccion.Programada:
                tipo = TipoEvento.RiegoProgramado;
                descripcion = $"Riego programado: {accion} {nombreActuador} en {zona.Nombre}" +
                              (comando.DuracionObjetivo is { } d ? $" por {d.TotalMinutes:0} min." : ".");
                break;
            default:
                tipo = TipoEvento.AccionManual; // RN-10: usuario, actuador, acción y fecha
                descripcion = $"{await NombreUsuarioAsync(usuarioId, ct)} ordenó {accion} {nombreActuador} en {zona.Nombre}" +
                              (motivo is null ? "." : $": {motivo}");
                break;
        }

        await eventos.RegistrarAsync(tipo, descripcion, zonaId: zona.ZonaId, usuarioId: usuarioId,
            actuador: actuador, accion: accion, regla: regla, valor: valor, ct: ct);
    }

    private async Task<string> NombreUsuarioAsync(int? usuarioId, CancellationToken ct)
    {
        if (usuarioId is null)
        {
            return "Sistema";
        }
        return await db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Nombre).FirstOrDefaultAsync(ct) ?? "Usuario";
    }

    /// <summary>Nombre del actuador como viaja en el JSON MQTT ("riego", "ventilacion", "iluminacion").</summary>
    public static string ValorMqtt(TipoActuador tipo) => tipo switch
    {
        TipoActuador.Riego => ValoresComando.Riego,
        TipoActuador.Ventilacion => ValoresComando.Ventilacion,
        _ => ValoresComando.Iluminacion
    };
}
