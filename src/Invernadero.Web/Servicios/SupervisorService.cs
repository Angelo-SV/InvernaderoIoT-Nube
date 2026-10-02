using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Revisa cada segundo el estado de las zonas (ESPECIFICACION_TECNICA.md §5.5):
/// - zonas que dejaron de enviar lecturas, con su alerta (RF-18, RF-37, RN-19, HU-16.1);
/// - comandos que el dispositivo no confirmó a tiempo, con su alerta (RF-30, RF-38);
/// - riegos que cumplieron su duración (RN-07, RN-14, RF-31).
/// En la Fase 6 se agrega el riego programado.
/// </summary>
public class SupervisorService(
    EstadoZonasCache cache,
    INotificadorTiempoReal notificador,
    IServiceScopeFactory scopeFactory,
    IOptions<OpcionesReglas> opcionesReglas,
    TimeProvider reloj,
    ILogger<SupervisorService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(TimeSpan.FromSeconds(1), reloj);
        try
        {
            while (await temporizador.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await RevisarAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Error en la revisión periódica del supervisor. Se reintenta en el siguiente segundo.");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
    }

    /// <summary>Una revisión. Es pública para poder probarla con un reloj simulado.</summary>
    public async Task RevisarAsync(CancellationToken ct = default)
    {
        var ahoraUtc = reloj.GetUtcNow().UtcDateTime;
        await RevisarDesconexionesAsync(ahoraUtc, ct);
        await RevisarComandosVencidosAsync(ahoraUtc, ct);
        await RevisarFinDeRiegoAsync(ahoraUtc, ct);
    }

    /// <summary>
    /// RF-30: un comando sin confirmar después de SegundosTimeoutComando se da por fallido.
    /// El actuador queda en su último estado confirmado y se avisa al usuario.
    /// (En la Fase 5 también se generará una alerta, RF-38.)
    /// </summary>
    private async Task RevisarComandosVencidosAsync(DateTime ahoraUtc, CancellationToken ct)
    {
        var segundos = opcionesReglas.Value.SegundosTimeoutComando;
        var vencidos = cache.QuitarPendientesVencidos(ahoraUtc, TimeSpan.FromSeconds(segundos));

        foreach (var vencido in vencidos)
        {
            var zona = vencido.Zona;
            var actuador = zona.Actuador(vencido.Tipo);
            var accion = TextosInterfaz.Accion(vencido.Comando.Encender);
            var nombreActuador = TextosInterfaz.Actuador(vencido.Tipo);
            var mensaje = $"{zona.Nombre}: el dispositivo no confirmó «{accion} {nombreActuador}» en {segundos} s. " +
                          $"Sigue {TextosInterfaz.Encendido(actuador.Encendido).ToLowerInvariant()}.";

            logger.LogWarning("Comando no confirmado: {Mensaje}", mensaje);
            await notificador.ActuadorAsync(zona.ZonaId, vencido.Tipo, actuador.Encendido, pendiente: false, ct);
            await notificador.ComandoFallidoAsync(zona.ZonaId, vencido.Tipo, mensaje, ct);

            using var scope = scopeFactory.CreateScope();
            var eventos = scope.ServiceProvider.GetRequiredService<ServicioEventos>();
            await eventos.RegistrarAsync(TipoEvento.ComandoNoConfirmado, mensaje,
                zonaId: zona.ZonaId, actuador: vencido.Tipo, accion: accion, ct: ct);

            // RF-38: alerta de Advertencia por el comando no confirmado.
            var alertas = scope.ServiceProvider.GetRequiredService<ServicioAlertas>();
            await alertas.RegistrarComandoNoConfirmadoAsync(zona.ZonaId, vencido.Tipo, mensaje, ct);
        }
    }

    /// <summary>
    /// RN-07, RN-13, RN-14, RF-31: apaga el riego cuando cumple su duración
    /// (automático: la del perfil; manual: el máximo configurado; programado: la del programa).
    /// Aplica aunque la zona esté en modo Manual, como protección contra olvidos.
    /// Si la zona está desconectada, lo intenta de nuevo en la siguiente revisión.
    /// </summary>
    private async Task RevisarFinDeRiegoAsync(DateTime ahoraUtc, CancellationToken ct)
    {
        foreach (var zona in cache.ObtenerInstantaneas())
        {
            var riego = zona.Actuador(TipoActuador.Riego);
            if (!riego.Encendido || riego.EstaPendiente || riego.EncendidoDesdeUtc is null
                || zona.Conexion != EstadoConexion.EnLinea)
            {
                continue;
            }

            var origen = riego.OrigenEncendido ?? OrigenAccion.Manual;
            var duracion = riego.DuracionObjetivo ?? (origen == OrigenAccion.Automatica
                ? TimeSpan.FromMinutes(zona.Perfil.DuracionRiegoMin)
                : TimeSpan.FromMinutes(opcionesReglas.Value.DuracionMaximaRiegoManualMin));

            if (ahoraUtc - riego.EncendidoDesdeUtc.Value < duracion)
            {
                continue;
            }

            var (regla, descripcionRiego) = origen switch
            {
                OrigenAccion.Automatica => ("RN-07", "Riego automático"),
                OrigenAccion.Programada => ("HU-22", "Riego programado"),
                _ => ("RN-14", "Riego manual")
            };
            var motivo = $"{descripcionRiego} cumplió su duración de {duracion.TotalMinutes:0.#} min ({regla})";

            // El apagado lo ordena el Sistema; un riego programado conserva su origen para la bitácora.
            using var scope = scopeFactory.CreateScope();
            var comandos = scope.ServiceProvider.GetRequiredService<ServicioComandos>();
            await comandos.EnviarAsync(zona.ZonaId, TipoActuador.Riego, encender: false,
                origen == OrigenAccion.Programada ? OrigenAccion.Programada : OrigenAccion.Automatica,
                regla: regla, valor: Math.Round((ahoraUtc - riego.EncendidoDesdeUtc.Value).TotalMinutes, 1),
                motivo: motivo, ct: ct);
        }
    }

    /// <summary>RF-18, RN-19: zonas que dejaron de enviar lecturas.</summary>
    private async Task RevisarDesconexionesAsync(DateTime ahoraUtc, CancellationToken ct)
    {
        var limite = TimeSpan.FromSeconds(opcionesReglas.Value.SegundosSinLecturasParaDesconexion);
        var desconectadas = cache.MarcarZonasSinLecturas(ahoraUtc, limite);

        foreach (var zona in desconectadas)
        {
            logger.LogWarning("{Zona} desconectada: sin lecturas por {Segundos} s.", zona.Nombre, limite.TotalSeconds);
            await notificador.EstadoZonaAsync(zona.ZonaId, EstadoConexion.Desconectada, zona.Modo, ct);

            using var scope = scopeFactory.CreateScope();
            var eventos = scope.ServiceProvider.GetRequiredService<ServicioEventos>();
            await eventos.RegistrarAsync(TipoEvento.Conexion,
                $"{zona.Nombre} desconectada: sin lecturas por {limite.TotalSeconds:0} s.", zonaId: zona.ZonaId, ct: ct);

            // RF-37: alerta Crítica de desconexión (se cierra sola al volver la conexión, RN-19).
            var alertas = scope.ServiceProvider.GetRequiredService<ServicioAlertas>();
            await alertas.RegistrarDesconexionAsync(zona.ZonaId, zona.Nombre, (int)limite.TotalSeconds, ct);

            // Si la zona regaba al desconectarse, el periodo de riego se cierra a la hora de la última lectura:
            // así los reportes no cuentan horas de riego sin confirmar (RF-44, RF-45; decisión de la Fase 6).
            // Si al volver sigue regando, el procesador abre un periodo nuevo.
            if (zona.Actuador(TipoActuador.Riego).Encendido && zona.UltimaLectura is not null)
            {
                var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
                var abierto = await db.PeriodosRiego
                    .Where(p => p.ZonaId == zona.ZonaId && p.FinUtc == null)
                    .OrderByDescending(p => p.InicioUtc)
                    .FirstOrDefaultAsync(ct);
                if (abierto is not null)
                {
                    abierto.FinUtc = zona.UltimaLectura.FechaUtc < abierto.InicioUtc ? abierto.InicioUtc : zona.UltimaLectura.FechaUtc;
                    await db.SaveChangesAsync(ct);
                }
            }
        }
    }
}
