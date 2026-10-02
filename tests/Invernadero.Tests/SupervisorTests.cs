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
/// Detección de zonas desconectadas con un reloj simulado (RF-18, RN-19, HU-16, decisión D7).
/// </summary>
public class SupervisorTests : IAsyncLifetime
{
    private const string Prefijo = "fidelitas-sc935-invernadero";
    private const string LecturaZona2 = """{"dispositivoId":"sim-zona2","temperatura":21,"humedadAire":70,"humedadSuelo":55,"luz":640}""";

    private readonly BaseDatosEnMemoria _bd = new();
    private readonly EstadoZonasCache _cache = new();
    private readonly NotificadorFalso _notificador = new();
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 9, 30, 18, 0, 0, TimeSpan.Zero));
    private ServiceProvider _servicios = null!;
    private SupervisorService _supervisor = null!;
    private ProcesadorMensajesService _procesador = null!;
    private int _idZona2;

    public async Task InitializeAsync()
    {
        var coleccion = new ServiceCollection();
        coleccion.AddScoped(_ => _bd.CrearContexto());
        coleccion.AddSingleton<TimeProvider>(_reloj);
        coleccion.AddSingleton(_cache);
        coleccion.AddSingleton<INotificadorTiempoReal>(_notificador);
        coleccion.AddScoped<ServicioEventos>();
        coleccion.AddScoped<ServicioAlertas>();
        _servicios = coleccion.BuildServiceProvider();

        using (var db = _bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, _reloj);
            await _cache.InicializarAsync(db);
            _idZona2 = (await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona2")).Id;
        }

        var scopes = _servicios.GetRequiredService<IServiceScopeFactory>();
        _supervisor = new SupervisorService(_cache, _notificador, scopes,
            Options.Create(new OpcionesReglas { SegundosSinLecturasParaDesconexion = 60 }),
            _reloj, new HoraCostaRica(Options.Create(new OpcionesInvernadero())), NullLogger<SupervisorService>.Instance);
        // La lectura de prueba es "normal", así que el motor de reglas no envía comandos.
        _procesador = new ProcesadorMensajesService(Channel.CreateUnbounded<MensajeEntrante>(), scopes, _cache, _notificador,
            new HoraCostaRica(Options.Create(new OpcionesInvernadero())), Options.Create(new OpcionesReglas()),
            Options.Create(new OpcionesMqtt { PrefijoTopics = Prefijo }), NullLogger<ProcesadorMensajesService>.Instance);
    }

    public async Task DisposeAsync()
    {
        await _servicios.DisposeAsync();
        _bd.Dispose();
    }

    /// <summary>Simula una lectura de la Zona 2 recibida "ahora" según el reloj simulado.</summary>
    private Task RecibirLecturaZona2Async() => _procesador.ProcesarAsync(
        new MensajeEntrante($"{Prefijo}/sim-zona2/lecturas", LecturaZona2, _reloj.GetUtcNow().UtcDateTime));

    private EstadoConexion ConexionZona2() => _cache.ObtenerInstantanea(_idZona2)!.Conexion;

    [Fact]
    public async Task Con61SegundosSinLecturas_LaZonaPasaADesconectada_RF18()
    {
        await RecibirLecturaZona2Async();

        _reloj.Advance(TimeSpan.FromSeconds(61));
        await _supervisor.RevisarAsync();

        Assert.Equal(EstadoConexion.Desconectada, ConexionZona2());
        Assert.Contains(_notificador.EstadosZona, e => e.ZonaId == _idZona2 && e.Conexion == EstadoConexion.Desconectada);

        using var db = _bd.CrearContexto();
        var evento = await db.EventosSistema.SingleAsync(e => e.Tipo == TipoEvento.Conexion);
        Assert.Equal(_idZona2, evento.ZonaId);
        Assert.Contains("desconectada", evento.Descripcion);
    }

    [Fact]
    public async Task A60SegundosExactos_SigueEnLinea_RN19()
    {
        await RecibirLecturaZona2Async();

        _reloj.Advance(TimeSpan.FromSeconds(60));
        await _supervisor.RevisarAsync();

        Assert.Equal(EstadoConexion.EnLinea, ConexionZona2());
    }

    [Fact]
    public async Task ElAvisoDeDesconexion_NoSeRepite()
    {
        await RecibirLecturaZona2Async();

        _reloj.Advance(TimeSpan.FromSeconds(61));
        await _supervisor.RevisarAsync();
        _reloj.Advance(TimeSpan.FromSeconds(30));
        await _supervisor.RevisarAsync();

        using var db = _bd.CrearContexto();
        Assert.Equal(1, await db.EventosSistema.CountAsync(e => e.Tipo == TipoEvento.Conexion));
    }

    [Fact]
    public async Task ZonaSinDatos_NuncaSeMarcaDesconectada_D7()
    {
        _reloj.Advance(TimeSpan.FromMinutes(10));
        await _supervisor.RevisarAsync();

        Assert.All(_cache.ObtenerInstantaneas(), z => Assert.Equal(EstadoConexion.SinDatos, z.Conexion));
        Assert.Empty(_notificador.EstadosZona);
    }

    [Fact]
    public async Task AlVolverLasLecturas_PasaAEnLineaConSuEvento_HU16()
    {
        await RecibirLecturaZona2Async();
        _reloj.Advance(TimeSpan.FromSeconds(61));
        await _supervisor.RevisarAsync();

        _reloj.Advance(TimeSpan.FromSeconds(5));
        await RecibirLecturaZona2Async();

        Assert.Equal(EstadoConexion.EnLinea, ConexionZona2());
        Assert.Equal(EstadoConexion.EnLinea, _notificador.EstadosZona.Last().Conexion);
        using var db = _bd.CrearContexto();
        var eventos = await db.EventosSistema.Where(e => e.Tipo == TipoEvento.Conexion).OrderBy(e => e.Id).ToListAsync();
        Assert.Equal(2, eventos.Count);
        Assert.Contains("volvió a estar en línea", eventos[1].Descripcion);
    }
}
