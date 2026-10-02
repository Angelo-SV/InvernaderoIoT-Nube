using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>
/// Riegos programados (HU-22, nota N7): se ejecutan a su hora solo en modo Automático y En línea,
/// una vez por día, dentro de una ventana de 5 minutos; si no, se omiten y quedan en la bitácora.
/// El reloj simulado empieza a las 12:00:00 hora de Costa Rica.
/// </summary>
public class RiegosProgramadosTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona2;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona2 = await _e.IdZonaAsync("sim-zona2");
        await _e.RecibirLecturaAsync("sim-zona2"); // En línea
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private async Task<ResultadoOperacion> ProgramarAsync(int hora, int minuto, int duracion = 1)
    {
        using var scope = _e.Servicios.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ServicioRiegosProgramados>()
            .CrearAsync(_zona2, new TimeOnly(hora, minuto), duracion, usuarioId: 2);
    }

    /// <summary>Avanza el reloj de a 5 s (con lecturas y el dispositivo confirmando enseguida) y revisa.</summary>
    private async Task PasarTiempoAsync(TimeSpan tiempo)
    {
        for (var t = TimeSpan.Zero; t < tiempo; t += TimeSpan.FromSeconds(5))
        {
            _e.Reloj.Advance(TimeSpan.FromSeconds(5));
            await _e.RecibirLecturaAsync("sim-zona2");
            await _e.Supervisor.RevisarAsync();

            var pendiente = _e.Cache.ObtenerInstantanea(_zona2)!.Actuadores.FirstOrDefault(a => a.EstaPendiente);
            if (pendiente is not null)
            {
                var comando = _e.Publicador.Publicados.Last().Comando;
                await _e.RecibirEstadoAsync("sim-zona2", riego: pendiente.Pendiente!.Encender, comandoId: comando.ComandoId);
            }
        }
    }

    private IEnumerable<PublicadorFalso.Publicacion> Encendidos() =>
        _e.Publicador.Publicados.Where(p => p.Comando.Actuador == ValoresComando.Riego && p.Comando.Accion == ValoresComando.Encender);

    [Fact]
    public async Task ALaHoraProgramada_RiegaPorLaDuracionYQuedaEnLaBitacora_HU22()
    {
        await ProgramarAsync(12, 1, duracion: 1);

        await PasarTiempoAsync(TimeSpan.FromSeconds(55)); // 12:00:55: todavía no
        Assert.Empty(Encendidos());

        await PasarTiempoAsync(TimeSpan.FromSeconds(10)); // 12:01:05: se ejecuta
        Assert.Single(Encendidos());
        Assert.Equal(OrigenAccion.Programada, _e.Cache.ObtenerInstantanea(_zona2)!.Actuador(TipoActuador.Riego).OrigenEncendido);

        await PasarTiempoAsync(TimeSpan.FromMinutes(1)); // al minuto se apaga solo
        Assert.False(_e.Cache.ObtenerInstantanea(_zona2)!.Actuador(TipoActuador.Riego).Encendido);

        using var db = _e.Bd.CrearContexto();
        Assert.Equal(OrigenAccion.Programada, (await db.PeriodosRiego.SingleAsync()).Origen);
        Assert.True(await db.EventosSistema.AnyAsync(x => x.Tipo == TipoEvento.RiegoProgramado && x.Descripcion.Contains("encender RIEGO")));
        Assert.Equal(new DateOnly(2026, 9, 30), (await db.RiegosProgramados.SingleAsync()).UltimaEjecucionFechaLocal);
    }

    [Fact]
    public async Task NoSeRepiteElMismoDia()
    {
        await ProgramarAsync(12, 1, duracion: 1);

        await PasarTiempoAsync(TimeSpan.FromMinutes(5)); // pasa toda la ventana

        Assert.Single(Encendidos());
    }

    [Fact]
    public async Task EnModoManual_SeOmiteYQuedaEnLaBitacora_N7()
    {
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 2));
        await ProgramarAsync(12, 1);

        await PasarTiempoAsync(TimeSpan.FromMinutes(2));

        Assert.Empty(Encendidos());
        using var db = _e.Bd.CrearContexto();
        var evento = await db.EventosSistema.SingleAsync(x => x.Tipo == TipoEvento.RiegoProgramado);
        Assert.Contains("omitido", evento.Descripcion);
        Assert.Contains("modo Manual", evento.Descripcion);
    }

    [Fact]
    public async Task FueraDeLaVentanaDe5Minutos_NoSeEjecuta()
    {
        await ProgramarAsync(11, 50); // ya pasaron 10 minutos

        await PasarTiempoAsync(TimeSpan.FromMinutes(1));

        Assert.Empty(Encendidos());
        using var db = _e.Bd.CrearContexto();
        Assert.Null((await db.RiegosProgramados.SingleAsync()).UltimaEjecucionFechaLocal);
    }

    [Fact]
    public async Task ProgramaDesactivado_NoSeEjecuta()
    {
        await ProgramarAsync(12, 1);
        int programaId;
        using (var db = _e.Bd.CrearContexto())
        {
            programaId = (await db.RiegosProgramados.SingleAsync()).Id;
        }
        using (var scope = _e.Servicios.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ServicioRiegosProgramados>().CambiarEstadoAsync(_zona2, programaId, false, 2);
        }

        await PasarTiempoAsync(TimeSpan.FromMinutes(2));

        Assert.Empty(Encendidos());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public async Task DuracionFueraDeLimites_SeRechaza(int duracion)
    {
        var resultado = await ProgramarAsync(12, 30, duracion);

        Assert.False(resultado.Exito);
        Assert.Contains("entre 1 y 60", resultado.Error);
    }
}
