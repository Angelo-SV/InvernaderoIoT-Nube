using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Tests;

/// <summary>
/// Si una zona se desconecta con el riego encendido, el periodo de riego se cierra a la hora de la última
/// lectura y, si al volver sigue regando, se abre uno nuevo (RF-44, RF-45; decisión de la Fase 6).
/// </summary>
public class PeriodoRiegoDesconexionTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona2;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona2 = await _e.IdZonaAsync("sim-zona2");
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 1));
        await _e.RecibirLecturaAsync("sim-zona2");
        // Riego encendido "desde fuera" (como si el dispositivo lo reportara): abre un periodo.
        await _e.RecibirEstadoAsync("sim-zona2", riego: true);
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private async Task<List<PeriodoRiego>> PeriodosAsync()
    {
        using var db = _e.Bd.CrearContexto();
        return await db.PeriodosRiego.OrderBy(p => p.Id).ToListAsync();
    }

    [Fact]
    public async Task AlDesconectarse_ElPeriodoSeCierraEnLaUltimaLectura()
    {
        _e.Reloj.Advance(TimeSpan.FromSeconds(30));
        await _e.RecibirLecturaAsync("sim-zona2");
        var ultimaLectura = _e.Reloj.GetUtcNow().UtcDateTime;

        _e.Reloj.Advance(TimeSpan.FromSeconds(61));
        await _e.Supervisor.RevisarAsync();

        var periodo = Assert.Single(await PeriodosAsync());
        Assert.Equal(ultimaLectura, periodo.FinUtc);
    }

    [Fact]
    public async Task AlVolverConElRiegoEncendido_SeAbreUnPeriodoNuevo()
    {
        _e.Reloj.Advance(TimeSpan.FromSeconds(61));
        await _e.Supervisor.RevisarAsync();
        _e.Reloj.Advance(TimeSpan.FromHours(2)); // estuvo desconectada 2 horas

        await _e.RecibirLecturaAsync("sim-zona2");
        var reconexion = _e.Reloj.GetUtcNow().UtcDateTime;

        var periodos = await PeriodosAsync();
        Assert.Equal(2, periodos.Count);
        Assert.NotNull(periodos[0].FinUtc);
        Assert.Equal(reconexion, periodos[1].InicioUtc);
        Assert.Null(periodos[1].FinUtc);
        Assert.Equal(periodos[0].Origen, periodos[1].Origen);

        // Las 2 horas desconectada no cuentan como riego: el primer periodo duró menos de 1 minuto.
        Assert.True(periodos[0].FinUtc!.Value - periodos[0].InicioUtc < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task AlVolverConElRiegoApagado_ElEstadoNoAbreNada()
    {
        _e.Reloj.Advance(TimeSpan.FromSeconds(61));
        await _e.Supervisor.RevisarAsync();
        _e.Reloj.Advance(TimeSpan.FromMinutes(5));

        await _e.RecibirEstadoAsync("sim-zona2", riego: false); // el dispositivo dice que ya no riega
        await _e.RecibirLecturaAsync("sim-zona2");

        Assert.Single(await PeriodosAsync());
    }
}
