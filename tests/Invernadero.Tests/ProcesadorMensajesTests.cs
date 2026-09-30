using System.Threading.Channels;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Mqtt;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Procesamiento de mensajes MQTT con una BD SQLite en memoria
/// (RF-15, RF-16, RF-17, RN-04, RNF-15).
/// </summary>
public class ProcesadorMensajesTests : IAsyncLifetime
{
    private const string Prefijo = "fidelitas-sc935-invernadero";

    private readonly BaseDatosEnMemoria _bd = new();
    private readonly EstadoZonasCache _cache = new();
    private readonly DateTime _ahoraUtc = new(2026, 9, 29, 18, 0, 0, DateTimeKind.Utc);
    private ServiceProvider _servicios = null!;
    private ProcesadorMensajesService _procesador = null!;

    public async Task InitializeAsync()
    {
        var coleccion = new ServiceCollection();
        coleccion.AddScoped(_ => _bd.CrearContexto());
        _servicios = coleccion.BuildServiceProvider();

        using (var db = _bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, new FakeTimeProvider(_ahoraUtc));
            await _cache.InicializarAsync(db);
        }

        _procesador = new ProcesadorMensajesService(
            Channel.CreateUnbounded<MensajeEntrante>(),
            _servicios.GetRequiredService<IServiceScopeFactory>(),
            _cache,
            Options.Create(new OpcionesMqtt { PrefijoTopics = Prefijo }),
            NullLogger<ProcesadorMensajesService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _servicios.DisposeAsync();
        _bd.Dispose();
    }

    private MensajeEntrante Mensaje(string dispositivo, string tipo, string json, int segundosDespues = 0) =>
        new($"{Prefijo}/{dispositivo}/{tipo}", json, _ahoraUtc.AddSeconds(segundosDespues));

    private static string Estado(string dispositivo, bool riego, bool ventilacion = false, bool iluminacion = false) =>
        $$"""{"dispositivoId":"{{dispositivo}}","comandoId":null,"riego":{{riego.ToString().ToLowerInvariant()}},"ventilacion":{{ventilacion.ToString().ToLowerInvariant()}},"iluminacion":{{iluminacion.ToString().ToLowerInvariant()}}}""";

    [Fact]
    public async Task LecturaValida_SeGuardaConZonaDispositivoYFecha_RF15_RF16()
    {
        var json = """{"dispositivoId":"sim-zona2","temperatura":21.5,"humedadAire":70,"humedadSuelo":55.2,"luz":640}""";

        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "lecturas", json));

        using var db = _bd.CrearContexto();
        var lectura = await db.Lecturas.SingleAsync();
        var zona = await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona2");
        Assert.Equal(zona.Id, lectura.ZonaId);
        Assert.Equal("sim-zona2", lectura.DispositivoId);
        Assert.Equal(_ahoraUtc, lectura.FechaUtc);
        Assert.Equal(DateTimeKind.Utc, lectura.FechaUtc.Kind);
        Assert.Equal(55.2, lectura.HumedadSuelo);

        var instantanea = _cache.ObtenerInstantaneas().Single(z => z.ZonaId == zona.Id);
        Assert.Equal(EstadoConexion.EnLinea, instantanea.Conexion);
        Assert.Equal(21.5, instantanea.UltimaLectura!.Temperatura);
    }

    [Fact]
    public async Task MensajesInvalidos_NoSeGuardan_YElProcesadorSigue_RNF15()
    {
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "lecturas", "{\"x\":"));
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "lecturas",
            """{"dispositivoId":"sim-zona2","temperatura":99,"humedadAire":70,"humedadSuelo":55,"luz":640}"""));
        await _procesador.ProcesarAsync(new MensajeEntrante("otro/topic", "{}", _ahoraUtc));

        // Después de los inválidos, una lectura válida se sigue guardando.
        await _procesador.ProcesarAsync(Mensaje("sim-zona3", "lecturas",
            """{"dispositivoId":"sim-zona3","temperatura":22,"humedadAire":68,"humedadSuelo":55,"luz":850}"""));

        using var db = _bd.CrearContexto();
        var lectura = await db.Lecturas.SingleAsync();
        Assert.Equal("sim-zona3", lectura.DispositivoId);
    }

    [Fact]
    public async Task EstadoConRiegoEncendido_ActualizaActuadorYAbrePeriodo_RF17()
    {
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "estado", Estado("sim-zona2", riego: true, ventilacion: true)));

        using var db = _bd.CrearContexto();
        var zonaId = (await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona2")).Id;
        var actuadores = await db.Actuadores.Where(a => a.ZonaId == zonaId).ToDictionaryAsync(a => a.Tipo);
        Assert.True(actuadores[TipoActuador.Riego].Encendido);
        Assert.True(actuadores[TipoActuador.Ventilacion].Encendido);
        Assert.False(actuadores[TipoActuador.Iluminacion].Encendido);

        var periodo = await db.PeriodosRiego.SingleAsync();
        Assert.Equal(zonaId, periodo.ZonaId);
        Assert.Equal(_ahoraUtc, periodo.InicioUtc);
        Assert.Null(periodo.FinUtc);
        Assert.True(_cache.EstaEncendido(zonaId, TipoActuador.Riego));
    }

    [Fact]
    public async Task EstadoConRiegoApagado_CierraElPeriodo_RF17()
    {
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "estado", Estado("sim-zona2", riego: true)));
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "estado", Estado("sim-zona2", riego: false), segundosDespues: 120));

        using var db = _bd.CrearContexto();
        var periodo = await db.PeriodosRiego.SingleAsync();
        Assert.Equal(_ahoraUtc.AddSeconds(120), periodo.FinUtc);
        Assert.Equal(DateTimeKind.Utc, periodo.FinUtc!.Value.Kind);

        var instantanea = _cache.ObtenerInstantaneas().Single(z => z.ZonaId == periodo.ZonaId);
        Assert.Equal(_ahoraUtc.AddSeconds(120), instantanea.UltimoFinRiegoUtc);
    }

    [Fact]
    public async Task EstadoRepetido_NoAbreOtroPeriodo()
    {
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "estado", Estado("sim-zona2", riego: true)));
        await _procesador.ProcesarAsync(Mensaje("sim-zona2", "estado", Estado("sim-zona2", riego: true), segundosDespues: 30));

        using var db = _bd.CrearContexto();
        Assert.Equal(1, await db.PeriodosRiego.CountAsync());
    }
}
