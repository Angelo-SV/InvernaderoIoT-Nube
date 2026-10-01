using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Tests;

/// <summary>
/// Reglas automáticas de punta a punta: lectura → motor → comando MQTT → confirmación → supervisor
/// (RF-32, RN-07, RN-09, RN-11, RN-12, HU-12, HU-14). Zona 1 = Tomate: suelo mínimo 35 %,
/// riego de 2 min y espera de 15 min. El reloj simulado empieza a las 12:00 hora de Costa Rica.
/// </summary>
public class ReglasAutomaticasTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona1;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona1 = await _e.IdZonaAsync("esp32-zona1");
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private IEnumerable<PublicadorFalso.Publicacion> EncendidosDeRiego() =>
        _e.Publicador.Publicados.Where(p => p.Comando.Actuador == ValoresComando.Riego && p.Comando.Accion == ValoresComando.Encender);

    /// <summary>El dispositivo confirma el último comando publicado (como haría el ESP32).</summary>
    private Task ConfirmarUltimoComandoAsync(bool riego)
    {
        var ultimo = _e.Publicador.Publicados.Last().Comando;
        return _e.RecibirEstadoAsync("esp32-zona1", riego: riego, comandoId: ultimo.ComandoId);
    }

    /// <summary>Avanza el reloj de a 5 s con el suelo seco (como el ESP32 con el potenciómetro bajo).</summary>
    private async Task PasarTiempoConSueloSecoAsync(TimeSpan tiempo)
    {
        for (var t = TimeSpan.Zero; t < tiempo; t += TimeSpan.FromSeconds(5))
        {
            _e.Reloj.Advance(TimeSpan.FromSeconds(5));
            await _e.RecibirLecturaAsync("esp32-zona1", suelo: 20);
            await _e.Supervisor.RevisarAsync();

            // El dispositivo confirma enseguida cualquier comando pendiente.
            var pendiente = _e.Cache.ObtenerInstantanea(_zona1)!.Actuadores.FirstOrDefault(a => a.EstaPendiente);
            if (pendiente is not null)
            {
                await ConfirmarUltimoComandoAsync(riego: pendiente.Pendiente!.Encender);
            }
        }
    }

    [Fact]
    public async Task SueloSecoEnAutomatico_EnciendeElRiego_HU12()
    {
        await _e.RecibirLecturaAsync("esp32-zona1", suelo: 20);

        var publicado = Assert.Single(EncendidosDeRiego());
        Assert.Equal("esp32-zona1", publicado.DispositivoId);

        using var db = _e.Bd.CrearContexto();
        var evento = await db.EventosSistema.SingleAsync(x => x.Tipo == TipoEvento.AccionAutomatica);
        Assert.Equal("RN-07", evento.Regla);
        Assert.Equal(20, evento.ValorObservado);
        Assert.Contains("Humedad del suelo 20 % < mínimo 35 % (RN-07)", evento.Descripcion); // HU-12.3: con su motivo
    }

    [Fact]
    public async Task SueloSecoEnManual_NoHaceNada_RN11()
    {
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona1, ModoZona.Manual, 1));

        await _e.RecibirLecturaAsync("esp32-zona1", temp: 40, suelo: 10, luz: 50);

        Assert.Empty(_e.Publicador.Publicados);
    }

    [Fact]
    public async Task CicloDeRiego_DuraDosMinutos_YNoSeRepiteAntesDe15_RN07()
    {
        // 1. Suelo seco → enciende y el dispositivo confirma.
        await _e.RecibirLecturaAsync("esp32-zona1", suelo: 20);
        await ConfirmarUltimoComandoAsync(riego: true);

        // 2. A los 2 min el supervisor lo apaga (y el dispositivo confirma).
        await PasarTiempoConSueloSecoAsync(TimeSpan.FromMinutes(2));
        Assert.Contains(_e.Publicador.Publicados, p => p.Comando.Accion == ValoresComando.Apagar);
        Assert.False(_e.Cache.ObtenerInstantanea(_zona1)!.Actuador(TipoActuador.Riego).Encendido);

        // 3. Durante los 15 min de espera no vuelve a encender, aunque el suelo siga seco.
        await PasarTiempoConSueloSecoAsync(TimeSpan.FromMinutes(14.5));
        Assert.Single(EncendidosDeRiego());

        // 4. Al cumplirse la espera, vuelve a regar.
        await PasarTiempoConSueloSecoAsync(TimeSpan.FromMinutes(1));
        Assert.Equal(2, EncendidosDeRiego().Count());
    }

    [Fact]
    public async Task AlVolverAAutomatico_ActuaConLaSiguienteLectura_RN12()
    {
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona1, ModoZona.Manual, 1));
        await _e.RecibirLecturaAsync("esp32-zona1", suelo: 20);
        Assert.Empty(_e.Publicador.Publicados);

        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona1, ModoZona.Automatico, 1));
        _e.Reloj.Advance(TimeSpan.FromSeconds(5));
        await _e.RecibirLecturaAsync("esp32-zona1", suelo: 20);

        Assert.Single(EncendidosDeRiego());
    }

    [Fact]
    public async Task DeNoche_NoEnciendeLaLuz_RN09_N9()
    {
        _e.Reloj.Advance(TimeSpan.FromHours(8)); // 12:00 → 20:00 hora de Costa Rica

        await _e.RecibirLecturaAsync("esp32-zona1", luz: 20);

        Assert.DoesNotContain(_e.Publicador.Publicados, p => p.Comando.Actuador == ValoresComando.Iluminacion);
    }

    [Fact]
    public async Task DeDiaConPocaLuz_EnciendeLaLuz_HU14()
    {
        await _e.RecibirLecturaAsync("esp32-zona1", luz: 300);

        Assert.Contains(_e.Publicador.Publicados,
            p => p.Comando.Actuador == ValoresComando.Iluminacion && p.Comando.Accion == ValoresComando.Encender);
    }
}
