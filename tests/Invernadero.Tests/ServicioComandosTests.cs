using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Tests;

/// <summary>Envío de comandos y cambio de modo (RF-26 a RF-30, RN-05, RN-10, HU-10, HU-11).</summary>
public class ServicioComandosTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona2;
    private int _operador;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona2 = await _e.IdZonaAsync("sim-zona2");
        _operador = await _e.IdUsuarioAsync("operador@invernadero.local");
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private Task<ResultadoOperacion> EncenderRiegoManualAsync() =>
        _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Riego, true, OrigenAccion.Manual, usuarioId: _operador));

    private EstadoActuador Riego() => _e.Cache.ObtenerInstantanea(_zona2)!.Actuador(TipoActuador.Riego);

    [Fact]
    public async Task ZonaSinDatos_RechazaElComando_HU10()
    {
        var resultado = await EncenderRiegoManualAsync();

        Assert.False(resultado.Exito);
        Assert.Contains("no está en línea", resultado.Error);
        Assert.Empty(_e.Publicador.Publicados);
    }

    [Fact]
    public async Task ZonaDesconectada_RechazaElComando_HU10()
    {
        await _e.RecibirLecturaAsync("sim-zona2");
        _e.Reloj.Advance(TimeSpan.FromSeconds(61));
        await _e.Supervisor.RevisarAsync();

        var resultado = await EncenderRiegoManualAsync();

        Assert.False(resultado.Exito);
        Assert.Empty(_e.Publicador.Publicados);
    }

    [Fact]
    public async Task ZonaEnLinea_PublicaElComandoYQuedaPendiente_RF29()
    {
        await _e.RecibirLecturaAsync("sim-zona2");

        var resultado = await EncenderRiegoManualAsync();

        Assert.True(resultado.Exito);
        var publicado = Assert.Single(_e.Publicador.Publicados);
        Assert.Equal("sim-zona2", publicado.DispositivoId);
        Assert.Equal(ValoresComando.Riego, publicado.Comando.Actuador);
        Assert.Equal(ValoresComando.Encender, publicado.Comando.Accion);
        Assert.True(Guid.TryParse(publicado.Comando.ComandoId, out _));

        // Sigue apagado (último estado confirmado) pero Pendiente (RF-30).
        Assert.False(Riego().Encendido);
        Assert.Equal(publicado.Comando.ComandoId, Riego().Pendiente!.ComandoId);
        Assert.Contains(_e.Notificador.Actuadores, a => a.Tipo == TipoActuador.Riego && a.Pendiente);
    }

    [Fact]
    public async Task ConComandoPendiente_RechazaOtro()
    {
        await _e.RecibirLecturaAsync("sim-zona2");
        await EncenderRiegoManualAsync();

        var segundo = await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Riego, false, OrigenAccion.Manual, _operador));

        Assert.False(segundo.Exito);
        Assert.Contains("pendiente", segundo.Error);
        Assert.Single(_e.Publicador.Publicados);
    }

    [Fact]
    public async Task ComandoIgualAlEstadoActual_NoSeEnvia_Idempotente()
    {
        await _e.RecibirLecturaAsync("sim-zona2");

        var resultado = await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Riego, false, OrigenAccion.Manual, _operador));

        Assert.True(resultado.Exito);
        Assert.Empty(_e.Publicador.Publicados);
        Assert.False(Riego().EstaPendiente);
    }

    [Fact]
    public async Task SinBroker_RechazaYQuitaElPendiente()
    {
        await _e.RecibirLecturaAsync("sim-zona2");
        _e.Publicador.HayBroker = false;

        var resultado = await EncenderRiegoManualAsync();

        Assert.False(resultado.Exito);
        Assert.Contains("broker", resultado.Error);
        Assert.False(Riego().EstaPendiente);
    }

    [Fact]
    public async Task AccionManual_QuedaEnLaBitacoraConElUsuario_RN10()
    {
        await _e.RecibirLecturaAsync("sim-zona2");

        await EncenderRiegoManualAsync();

        using var db = _e.Bd.CrearContexto();
        var evento = await db.EventosSistema.SingleAsync(x => x.Tipo == TipoEvento.AccionManual);
        Assert.Equal(_operador, evento.UsuarioId);
        Assert.Equal(TipoActuador.Riego, evento.Actuador);
        Assert.Equal("encender", evento.Accion);
        Assert.Contains("Operador ordenó encender RIEGO en Zona 2 · Lechuga", evento.Descripcion);
    }

    [Fact]
    public async Task AccionAutomatica_QuedaEnLaBitacoraConReglaYValor_RN05()
    {
        await _e.RecibirLecturaAsync("sim-zona2");

        await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Ventilacion, true, OrigenAccion.Automatica,
            regla: "RN-08", valor: 31.2, motivo: "Temperatura 31.2 °C > máximo 24 °C (RN-08)"));

        using var db = _e.Bd.CrearContexto();
        var evento = await db.EventosSistema.SingleAsync(x => x.Tipo == TipoEvento.AccionAutomatica);
        Assert.Null(evento.UsuarioId);
        Assert.Equal("RN-08", evento.Regla);
        Assert.Equal(31.2, evento.ValorObservado);
        Assert.Contains("Sistema ordenó encender VENTILACIÓN", evento.Descripcion);
        Assert.Contains("(RN-08)", evento.Descripcion);
    }

    [Fact]
    public async Task ElRiegoGuardaSuDuracionObjetivo_SegunElOrigen_RN07_RN14()
    {
        await _e.RecibirLecturaAsync("sim-zona2");

        await EncenderRiegoManualAsync();

        Assert.Equal(TimeSpan.FromMinutes(10), Riego().Pendiente!.DuracionObjetivo); // manual: máximo configurado
    }

    [Fact]
    public async Task CambiarModo_SeGuardaEnLaBdYEnLaCache_HU11()
    {
        var resultado = await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, _operador));

        Assert.True(resultado.Exito);
        Assert.Equal(ModoZona.Manual, _e.Cache.ObtenerInstantanea(_zona2)!.Modo);
        using var db = _e.Bd.CrearContexto();
        Assert.Equal(ModoZona.Manual, (await db.Zonas.SingleAsync(z => z.Id == _zona2)).Modo); // se conserva al reiniciar (HU-11.3)
        Assert.True(await db.EventosSistema.AnyAsync(x => x.Tipo == TipoEvento.CambioModo && x.UsuarioId == _operador));
        Assert.Contains(_e.Notificador.EstadosZona, x => x.ZonaId == _zona2 && x.Modo == ModoZona.Manual);
    }

    // ---------------- Confirmación del dispositivo (RF-30) ----------------

    [Fact]
    public async Task EstadoConElComandoId_ConfirmaYGuardaElOrigen_RF30()
    {
        await _e.RecibirLecturaAsync("sim-zona2");
        await EncenderRiegoManualAsync();
        var comandoId = _e.Publicador.Publicados.Single().Comando.ComandoId;

        await _e.RecibirEstadoAsync("sim-zona2", riego: true, comandoId: comandoId);

        Assert.True(Riego().Encendido);
        Assert.False(Riego().EstaPendiente);
        Assert.Equal(OrigenAccion.Manual, Riego().OrigenEncendido);
        Assert.Equal(TimeSpan.FromMinutes(10), Riego().DuracionObjetivo);
        Assert.Contains(_e.Notificador.Actuadores, a => a.Tipo == TipoActuador.Riego && a.Encendido && !a.Pendiente);
    }

    [Fact]
    public async Task EstadoSinComandoId_NoQuitaElPendiente()
    {
        await _e.RecibirLecturaAsync("sim-zona2");
        await EncenderRiegoManualAsync();

        await _e.RecibirEstadoAsync("sim-zona2", riego: false); // estado periódico

        Assert.True(Riego().EstaPendiente);
    }

    [Fact]
    public async Task RiegoAutomaticoConfirmado_AbrePeriodoConOrigenAutomatico()
    {
        await _e.RecibirLecturaAsync("sim-zona2");
        await _e.ConComandosAsync(s => s.EnviarAsync(_zona2, TipoActuador.Riego, true, OrigenAccion.Automatica, regla: "RN-07"));
        var comandoId = _e.Publicador.Publicados.Single().Comando.ComandoId;

        await _e.RecibirEstadoAsync("sim-zona2", riego: true, comandoId: comandoId);

        using var db = _e.Bd.CrearContexto();
        var periodo = await db.PeriodosRiego.SingleAsync();
        Assert.Equal(OrigenAccion.Automatica, periodo.Origen);
        Assert.Equal(TimeSpan.FromMinutes(2), Riego().DuracionObjetivo); // perfil Lechuga: 2 min
    }
}
