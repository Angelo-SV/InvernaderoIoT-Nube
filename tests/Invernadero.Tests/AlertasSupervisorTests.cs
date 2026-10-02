using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Tests;

/// <summary>
/// Alertas que genera el supervisor: desconexión (RF-37, RN-19, HU-16) y comando no confirmado (RF-38).
/// </summary>
public class AlertasSupervisorTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona3;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona3 = await _e.IdZonaAsync("sim-zona3");
        await _e.RecibirLecturaAsync("sim-zona3"); // En línea
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private async Task<List<Alerta>> AlertasAsync()
    {
        using var db = _e.Bd.CrearContexto();
        return await db.Alertas.OrderBy(a => a.Id).ToListAsync();
    }

    [Fact]
    public async Task ZonaSinLecturas60Segundos_GeneraAlertaCriticaDeDesconexion_HU16()
    {
        _e.Reloj.Advance(TimeSpan.FromSeconds(61));
        await _e.Supervisor.RevisarAsync();
        _e.Reloj.Advance(TimeSpan.FromSeconds(30));
        await _e.Supervisor.RevisarAsync(); // no se duplica

        var alerta = Assert.Single(await AlertasAsync());
        Assert.Equal(_zona3, alerta.ZonaId);
        Assert.Equal(TipoAlerta.Desconexion, alerta.Tipo);
        Assert.Equal(Severidad.Critica, alerta.Severidad);
        Assert.Equal(EstadoAlerta.Activa, alerta.Estado);
        Assert.Contains("sin lecturas por 60 s", alerta.Mensaje);
        Assert.Equal(1, _e.Notificador.TotalesAlertas.Last());
    }

    [Fact]
    public async Task AlVolverLaConexion_LaAlertaSeCierraSola_RN19()
    {
        _e.Reloj.Advance(TimeSpan.FromSeconds(61));
        await _e.Supervisor.RevisarAsync();

        _e.Reloj.Advance(TimeSpan.FromSeconds(5));
        await _e.RecibirLecturaAsync("sim-zona3");

        var alerta = Assert.Single(await AlertasAsync());
        Assert.Equal(EstadoAlerta.Atendida, alerta.Estado);
        Assert.Null(alerta.AtendidaPorUsuarioId);
        Assert.Equal(ServicioAlertas.ComentarioCierreAutomatico, alerta.Comentario);
        Assert.Equal(_e.Reloj.GetUtcNow().UtcDateTime, alerta.FechaAtencionUtc);
        Assert.Equal(0, _e.Notificador.TotalesAlertas.Last());
    }

    [Fact]
    public async Task ComandoNoConfirmado_GeneraAlertaDeAdvertencia_RF38()
    {
        await _e.ConComandosAsync(s => s.EnviarAsync(_zona3, TipoActuador.Ventilacion, true, OrigenAccion.Manual, usuarioId: 2));

        _e.Reloj.Advance(TimeSpan.FromSeconds(10));
        await _e.Supervisor.RevisarAsync();

        var alerta = Assert.Single(await AlertasAsync());
        Assert.Equal(TipoAlerta.ComandoNoConfirmado, alerta.Tipo);
        Assert.Equal(TipoActuador.Ventilacion, alerta.Actuador);
        Assert.Equal(Severidad.Advertencia, alerta.Severidad);
        Assert.Contains("no confirmó «encender Ventilación»", alerta.Mensaje);
    }

    [Fact]
    public async Task OtroComandoNoConfirmadoDelMismoActuador_NoDuplicaLaAlerta_RN17()
    {
        for (var i = 0; i < 2; i++)
        {
            await _e.ConComandosAsync(s => s.EnviarAsync(_zona3, TipoActuador.Ventilacion, true, OrigenAccion.Manual, usuarioId: 2));
            _e.Reloj.Advance(TimeSpan.FromSeconds(10));
            await _e.RecibirLecturaAsync("sim-zona3");
            await _e.Supervisor.RevisarAsync();
        }

        Assert.Single(await AlertasAsync());
    }
}
