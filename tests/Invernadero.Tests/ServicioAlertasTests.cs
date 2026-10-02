using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>
/// Alertas por lecturas con BD SQLite en memoria: sin duplicados, elevación de severidad y atención
/// (RF-36, RF-39, RF-41, RN-11, RN-17, RN-23, HU-17, HU-18). Zona 2 = Lechuga: temperatura 15-24 °C.
/// El reloj simulado está a las 12:00 hora de Costa Rica.
/// </summary>
public class ServicioAlertasTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona2;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona2 = await _e.IdZonaAsync("sim-zona2");
        // Las pruebas se hacen en Manual para que las reglas no envíen comandos (las alertas se generan igual, RN-11).
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 1));
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    private async Task LecturaAsync(double temp, double suelo = 60)
    {
        _e.Reloj.Advance(TimeSpan.FromSeconds(5));
        await _e.RecibirLecturaAsync("sim-zona2", temp: temp, suelo: suelo);
    }

    private async Task<List<Alerta>> AlertasAsync()
    {
        using var db = _e.Bd.CrearContexto();
        return await db.Alertas.OrderBy(a => a.Id).ToListAsync();
    }

    private async Task<ResultadoOperacion> AtenderAsync(int alertaId, int usuarioId, string? comentario)
    {
        using var scope = _e.Servicios.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ServicioAlertas>().AtenderAsync(alertaId, usuarioId, comentario);
    }

    [Fact]
    public async Task LecturaFueraDeRango_CreaUnaAlertaConSuEventoYElTotal_RF36_HU17()
    {
        await LecturaAsync(temp: 26);

        var alerta = Assert.Single(await AlertasAsync());
        Assert.Equal(_zona2, alerta.ZonaId);
        Assert.Equal(TipoAlerta.FueraDeRango, alerta.Tipo);
        Assert.Equal(Variable.Temperatura, alerta.Variable);
        Assert.Equal(26, alerta.ValorObservado);
        Assert.Equal(24, alerta.Umbral);
        Assert.Equal(Severidad.Advertencia, alerta.Severidad);
        Assert.Equal(EstadoAlerta.Activa, alerta.Estado);
        Assert.Equal(DateTimeKind.Utc, alerta.FechaCreacionUtc.Kind);

        Assert.Equal(1, _e.Notificador.TotalesAlertas.Last()); // contador del encabezado (RF-42)
        using var db = _e.Bd.CrearContexto();
        var evento = await db.EventosSistema.SingleAsync(x => x.Tipo == TipoEvento.AlertaGenerada);
        Assert.Contains("Nueva alerta Advertencia: Temperatura 26 °C supera el máximo de 24 °C", evento.Descripcion);
    }

    [Fact]
    public async Task VariasLecturasFueraDeRango_NoDuplicanLaAlerta_RN17()
    {
        await LecturaAsync(temp: 26);
        await LecturaAsync(temp: 26.5);
        await LecturaAsync(temp: 27);

        Assert.Single(await AlertasAsync());
    }

    [Fact]
    public async Task EscenarioCalorExtremo_UnaSolaAlertaQueEscalaACritica_Fase5()
    {
        // Advertencia (26 °C) → Crítica (31 °C, se aleja 7 °C del máximo de 24) → más calor.
        await LecturaAsync(temp: 26);
        await LecturaAsync(temp: 31);
        await LecturaAsync(temp: 33);

        var alerta = Assert.Single(await AlertasAsync());
        Assert.Equal(Severidad.Critica, alerta.Severidad);
        Assert.Equal(31, alerta.ValorObservado); // el valor que la elevó
        using var db = _e.Bd.CrearContexto();
        Assert.True(await db.EventosSistema.AnyAsync(x => x.Descripcion.StartsWith("Alerta elevada a Crítica")));
    }

    [Fact]
    public async Task UnaAlertaCritica_NoBajaAAdvertencia()
    {
        await LecturaAsync(temp: 31);
        await LecturaAsync(temp: 25);

        var alerta = Assert.Single(await AlertasAsync());
        Assert.Equal(Severidad.Critica, alerta.Severidad);
    }

    [Fact]
    public async Task CadaVariable_TieneSuPropiaAlerta()
    {
        await LecturaAsync(temp: 26, suelo: 30); // temperatura alta y suelo bajo (mínimo 45)

        var alertas = await AlertasAsync();
        Assert.Equal(2, alertas.Count);
        Assert.Contains(alertas, a => a.Variable == Variable.HumedadSuelo && a.Umbral == 45);
    }

    [Fact]
    public async Task LecturaInvalida_NoGeneraAlerta_RN23()
    {
        await _e.Procesador.ProcesarAsync(new Invernadero.Web.Mqtt.MensajeEntrante(
            $"{EntornoComandos.Prefijo}/sim-zona2/lecturas",
            """{"dispositivoId":"sim-zona2","temperatura":70,"humedadAire":70,"humedadSuelo":60,"luz":800}""",
            _e.Reloj.GetUtcNow().UtcDateTime));

        Assert.Empty(await AlertasAsync());
    }

    [Fact]
    public async Task AtenderAlerta_GuardaQuienCuandoYComentario_HU18()
    {
        await LecturaAsync(temp: 26);
        var alerta = Assert.Single(await AlertasAsync());
        var operador = await _e.IdUsuarioAsync("operador@invernadero.local");

        var resultado = await AtenderAsync(alerta.Id, operador, "  Se abrió la ventila del techo  ");

        Assert.True(resultado.Exito);
        var atendida = Assert.Single(await AlertasAsync());
        Assert.Equal(EstadoAlerta.Atendida, atendida.Estado);
        Assert.Equal(operador, atendida.AtendidaPorUsuarioId);
        Assert.Equal(_e.Reloj.GetUtcNow().UtcDateTime, atendida.FechaAtencionUtc);
        Assert.Equal("Se abrió la ventila del techo", atendida.Comentario);
        Assert.Equal(0, _e.Notificador.TotalesAlertas.Last());
        using var db = _e.Bd.CrearContexto();
        Assert.True(await db.EventosSistema.AnyAsync(x => x.Tipo == TipoEvento.AlertaAtendida && x.UsuarioId == operador));
    }

    [Fact]
    public async Task AtenderSinComentario_EsValido_YDosVecesDaError()
    {
        await LecturaAsync(temp: 26);
        var alerta = Assert.Single(await AlertasAsync());

        Assert.True((await AtenderAsync(alerta.Id, 1, null)).Exito);
        var segunda = await AtenderAsync(alerta.Id, 1, null);

        Assert.False(segunda.Exito);
        Assert.Contains("ya fue atendida", segunda.Error);
    }

    [Fact]
    public async Task ComentarioDeMasDe500Caracteres_SeRechaza()
    {
        await LecturaAsync(temp: 26);
        var alerta = Assert.Single(await AlertasAsync());

        var resultado = await AtenderAsync(alerta.Id, 1, new string('x', 501));

        Assert.False(resultado.Exito);
        Assert.Equal(EstadoAlerta.Activa, Assert.Single(await AlertasAsync()).Estado);
    }

    [Fact]
    public async Task TrasAtender_SiSigueFueraDeRango_SeCreaUnaNueva_S2()
    {
        await LecturaAsync(temp: 26);
        await AtenderAsync((await AlertasAsync()).Single().Id, 1, null);

        await LecturaAsync(temp: 26);

        var alertas = await AlertasAsync();
        Assert.Equal(2, alertas.Count);
        Assert.Equal(EstadoAlerta.Activa, alertas[1].Estado);
    }
}
