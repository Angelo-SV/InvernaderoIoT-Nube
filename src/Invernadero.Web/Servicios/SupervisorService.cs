using Invernadero.Web.Configuracion;
using Invernadero.Web.Dominio;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Revisa cada segundo el estado de las zonas (ESPECIFICACION_TECNICA.md §5.5).
/// Fase 3: detecta las zonas que dejaron de enviar lecturas (RF-18, RN-19, HU-16.1).
/// En fases siguientes aquí se agregan: timeout de comandos y fin de riego (Fase 4),
/// alertas de desconexión (Fase 5) y riego programado (Fase 6).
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
        var limite = TimeSpan.FromSeconds(opcionesReglas.Value.SegundosSinLecturasParaDesconexion);
        var desconectadas = cache.MarcarZonasSinLecturas(reloj.GetUtcNow().UtcDateTime, limite);

        foreach (var zona in desconectadas)
        {
            logger.LogWarning("{Zona} desconectada: sin lecturas por {Segundos} s.", zona.Nombre, limite.TotalSeconds);
            await notificador.EstadoZonaAsync(zona.ZonaId, EstadoConexion.Desconectada, zona.Modo, ct);

            using var scope = scopeFactory.CreateScope();
            var eventos = scope.ServiceProvider.GetRequiredService<ServicioEventos>();
            await eventos.RegistrarAsync(TipoEvento.Conexion,
                $"{zona.Nombre} desconectada: sin lecturas por {limite.TotalSeconds:0} s.", zonaId: zona.ZonaId, ct: ct);
        }
    }
}
