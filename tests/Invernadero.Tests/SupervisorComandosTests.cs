using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Tests;

/// <summary>
/// Supervisor con reloj simulado: comandos sin confirmar (RF-30) y apagado automático del riego
/// (RN-07, RN-13, RN-14, RF-31).
/// </summary>
public class SupervisorComandosTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona2;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona2 = await _e.IdZonaAsync("sim-zona2");
        await _e.RecibirLecturaAsync("sim-zona2"); // la zona queda En línea
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private EstadoActuador Actuador(TipoActuador tipo) => _e.Cache.ObtenerInstantanea(_zona2)!.Actuador(tipo);

    /// <summary>Avanza el reloj de a 5 s, enviando lecturas para que la zona siga En línea, y revisa.</summary>
    private async Task PasarTiempoAsync(TimeSpan tiempo)
    {
        var paso = TimeSpan.FromSeconds(5);
        for (var t = TimeSpan.Zero; t < tiempo; t += paso)
        {
            _e.Reloj.Advance(paso);
            await _e.RecibirLecturaAsync("sim-zona2");
            await _e.Supervisor.RevisarAsync();
        }
    }

    private async Task<string> EncenderYConfirmarRiegoAsync(OrigenAccion origen)
    {
        await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Riego, true, origen, usuarioId: 2, regla: "RN-07"));
        var comandoId = _e.Publicador.Publicados.Last().Comando.ComandoId;
        await _e.RecibirEstadoAsync("sim-zona2", riego: true, comandoId: comandoId);
        return comandoId;
    }

    // ---------------- Timeout de comandos (RF-30) ----------------

    [Fact]
    public async Task ComandoSinConfirmar_FallaALos10Segundos_RF30()
    {
        await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Ventilacion, true, OrigenAccion.Manual, usuarioId: 2));

        _e.Reloj.Advance(TimeSpan.FromSeconds(9));
        await _e.Supervisor.RevisarAsync();
        Assert.True(Actuador(TipoActuador.Ventilacion).EstaPendiente); // a los 9 s todavía espera

        _e.Reloj.Advance(TimeSpan.FromSeconds(1));
        await _e.Supervisor.RevisarAsync();

        Assert.False(Actuador(TipoActuador.Ventilacion).EstaPendiente);
        Assert.False(Actuador(TipoActuador.Ventilacion).Encendido); // vuelve al último estado confirmado
        var fallo = Assert.Single(_e.Notificador.ComandosFallidos);
        Assert.Equal(TipoActuador.Ventilacion, fallo.Tipo);
        Assert.Contains("no confirmó «encender Ventilación» en 10 s", fallo.Mensaje);

        using var db = _e.Bd.CrearContexto();
        Assert.True(await db.EventosSistema.AnyAsync(x => x.Tipo == TipoEvento.ComandoNoConfirmado && x.ZonaId == _zona2));
    }

    [Fact]
    public async Task ComandoConfirmadoATiempo_NoFalla()
    {
        await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Ventilacion, true, OrigenAccion.Manual, usuarioId: 2));
        var comandoId = _e.Publicador.Publicados.Single().Comando.ComandoId;

        _e.Reloj.Advance(TimeSpan.FromSeconds(1));
        await _e.RecibirEstadoAsync("sim-zona2", riego: false, ventilacion: true, comandoId: comandoId);
        _e.Reloj.Advance(TimeSpan.FromSeconds(15));
        await _e.Supervisor.RevisarAsync();

        Assert.Empty(_e.Notificador.ComandosFallidos);
        Assert.True(Actuador(TipoActuador.Ventilacion).Encendido);
    }

    // ---------------- Fin de riego (RN-07, RN-14) ----------------

    [Fact]
    public async Task RiegoAutomatico_SeApagaALos2Minutos_RN07()
    {
        await EncenderYConfirmarRiegoAsync(OrigenAccion.Automatica);

        await PasarTiempoAsync(TimeSpan.FromSeconds(115));
        Assert.DoesNotContain(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);

        await PasarTiempoAsync(TimeSpan.FromSeconds(5)); // 2 min exactos

        var apagado = Assert.Single(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);
        Assert.Equal(ValoresComando.Riego, apagado.Comando.Actuador);
        using var db = _e.Bd.CrearContexto();
        var evento = await db.EventosSistema.OrderBy(x => x.Id).LastAsync(x => x.Tipo == TipoEvento.AccionAutomatica);
        Assert.Equal("RN-07", evento.Regla);
        Assert.Contains("Riego automático cumplió su duración de 2 min (RN-07)", evento.Descripcion);
    }

    [Fact]
    public async Task RiegoManual_SeApagaAlCumplirElMaximo_RN14()
    {
        await EncenderYConfirmarRiegoAsync(OrigenAccion.Manual);

        await PasarTiempoAsync(TimeSpan.FromMinutes(9));
        Assert.DoesNotContain(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);

        await PasarTiempoAsync(TimeSpan.FromMinutes(1));

        Assert.Single(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);
        using var db = _e.Bd.CrearContexto();
        Assert.True(await db.EventosSistema.AnyAsync(x => x.Regla == "RN-14"));
    }

    [Fact]
    public async Task RiegoManual_SeApagaAunqueLaZonaEsteEnModoManual_RN14()
    {
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 2));
        await EncenderYConfirmarRiegoAsync(OrigenAccion.Manual);

        await PasarTiempoAsync(TimeSpan.FromMinutes(10));

        Assert.Single(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);
    }

    [Fact]
    public async Task ElApagado_NoSeRepiteMientrasEstaPendiente()
    {
        await EncenderYConfirmarRiegoAsync(OrigenAccion.Automatica);

        await PasarTiempoAsync(TimeSpan.FromMinutes(2));
        _e.Reloj.Advance(TimeSpan.FromSeconds(3));
        await _e.Supervisor.RevisarAsync();

        Assert.Single(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);
    }
}
