using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Versión publicada (CLAUDE.md §11): cada hora borra las lecturas con más de DiasRetencionLecturas días,
/// para que la base de datos no crezca sin límite (3 zonas generan unas 52 000 lecturas por día).
/// Alertas, eventos y periodos de riego se conservan. Con 0 días (el valor por defecto) no borra nada.
/// </summary>
public class RetencionLecturasService(
    IServiceScopeFactory scopeFactory,
    IOptions<OpcionesInvernadero> opciones,
    TimeProvider reloj,
    ILogger<RetencionLecturasService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (opciones.Value.DiasRetencionLecturas <= 0)
        {
            return; // se conservan todas
        }

        using var temporizador = new PeriodicTimer(TimeSpan.FromHours(1), reloj);
        try
        {
            do
            {
                try
                {
                    await BorrarAntiguasAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "No se pudieron borrar las lecturas antiguas. Se reintenta en una hora.");
                }
            }
            while (await temporizador.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // La aplicación se está deteniendo.
        }
    }

    /// <summary>Un borrado. Es público para poder probarlo con un reloj simulado. Devuelve cuántas borró.</summary>
    public async Task<int> BorrarAntiguasAsync(CancellationToken ct = default)
    {
        var dias = opciones.Value.DiasRetencionLecturas;
        if (dias <= 0)
        {
            return 0;
        }

        var limiteUtc = reloj.GetUtcNow().UtcDateTime.AddDays(-dias);
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();

        // Se borra zona por zona para aprovechar el índice (ZonaId, FechaUtc).
        var borradas = 0;
        foreach (var zonaId in await db.Zonas.Select(z => z.Id).ToListAsync(ct))
        {
            borradas += await db.Lecturas.Where(l => l.ZonaId == zonaId && l.FechaUtc < limiteUtc).ExecuteDeleteAsync(ct);
        }

        if (borradas > 0)
        {
            logger.LogInformation("Se borraron {Cantidad} lecturas con más de {Dias} días.", borradas, dias);
        }
        return borradas;
    }
}
