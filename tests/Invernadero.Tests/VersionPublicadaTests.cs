using Invernadero.Simulacion;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Invernadero.Tests;

/// <summary>
/// Funciones de la versión publicada (CLAUDE.md §11): modo demo, borrado de lecturas viejas,
/// regreso a Automático y protección de la cuenta demo.
/// </summary>
public class VersionPublicadaTests : IAsyncLifetime
{
    private EntornoComandos _e = null!;
    private int _zona2;

    public async Task InitializeAsync()
    {
        _e = await EntornoComandos.CrearAsync();
        _zona2 = await _e.IdZonaAsync("sim-zona2");
    }

    public async Task DisposeAsync() => await _e.DisposeAsync();

    // ---------------- Modo demo ----------------

    [Fact]
    public void ModoDemo_ApagadoPorDefecto()
    {
        using var fabrica = new FabricaWebPruebas();

        Assert.False(fabrica.Services.GetRequiredService<IOptions<OpcionesDemo>>().Value.Activo);
        Assert.DoesNotContain(fabrica.Services.GetServices<IHostedService>(), s => s is SimuladorDemoService);
    }

    [Fact]
    public async Task ModoDemo_Activo_SimulaLas3ZonasConElBrokerYPrefijoDeLaWeb()
    {
        using var fabricaBase = new FabricaWebPruebas();
        using var fabrica = fabricaBase.WithWebHostBuilder(b =>
        {
            b.UseSetting("Demo:Activo", "true");
            b.UseSetting("Mqtt:Host", "127.0.0.1"); // la prueba no sale al broker público
            b.UseSetting("Mqtt:Puerto", "1");
            b.UseSetting("Mqtt:PrefijoTopics", "prefijo-de-prueba");
        });

        Assert.Single(fabrica.Services.GetServices<IHostedService>(), s => s is SimuladorDemoService);
        var config = SimuladorDemoService.CrearConfiguracion(
            fabrica.Services.GetRequiredService<IOptions<OpcionesDemo>>().Value,
            fabrica.Services.GetRequiredService<IOptions<OpcionesMqtt>>().Value,
            fabrica.Services.GetRequiredService<IOptions<OpcionesInvernadero>>().Value);
        Assert.Equal("prefijo-de-prueba", config.Mqtt.PrefijoTopics);
        Assert.Equal("127.0.0.1", config.Mqtt.Host);

        // Cada dispositivo simulado corresponde a una zona inicial.
        using var db = _e.Bd.CrearContexto();
        var zonas = await db.Zonas.Select(z => z.DispositivoId).OrderBy(d => d).ToListAsync();
        Assert.Equal(zonas, config.Dispositivos.Select(d => d.DispositivoId).Order());
    }

    [Fact]
    public async Task Motor_MideTodosLosDispositivos_YSeDetieneAlCancelar()
    {
        var config = new ConfiguracionSimulador
        {
            Mqtt = new ConfiguracionMqtt { Host = "127.0.0.1", Puerto = 1 }, // sin broker
            Dispositivos = [new() { DispositivoId = "a", TempBase = 20 }, new() { DispositivoId = "b", TempBase = 20 }]
        };
        var motor = new MotorSimulacion(config, TimeProvider.System, _ => { }, _ => { });
        using var cancelacion = new CancellationTokenSource();
        var medidos = new List<string>();

        await motor.EjecutarAsync(ciclo =>
        {
            Assert.False(ciclo.Publicado);
            medidos.Add(ciclo.Dispositivo.Id);
            if (medidos.Count == 2)
            {
                cancelacion.Cancel();
            }
        }, cancelacion.Token).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(["a", "b"], medidos);
    }

    // ---------------- Borrado de lecturas viejas ----------------

    private RetencionLecturasService CrearRetencion(int dias) => new(
        _e.Servicios.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(new OpcionesInvernadero { DiasRetencionLecturas = dias }),
        _e.Reloj, NullLogger<RetencionLecturasService>.Instance);

    private async Task AgregarLecturasAsync(params int[] diasDeAntiguedad)
    {
        var ahora = _e.Reloj.GetUtcNow().UtcDateTime;
        using var db = _e.Bd.CrearContexto();
        db.Lecturas.AddRange(diasDeAntiguedad.Select(d => new Lectura
        {
            ZonaId = _zona2, DispositivoId = "sim-zona2", FechaUtc = ahora.AddDays(-d)
        }));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Retencion_BorraSoloLasLecturasMasViejasQueElLimite()
    {
        await AgregarLecturasAsync(0, 31, 35, 36, 90);

        Assert.Equal(2, await CrearRetencion(35).BorrarAntiguasAsync());

        using var db = _e.Bd.CrearContexto();
        var limite = _e.Reloj.GetUtcNow().UtcDateTime.AddDays(-35);
        Assert.Equal(3, await db.Lecturas.CountAsync());
        Assert.True(await db.Lecturas.AllAsync(l => l.FechaUtc >= limite));
    }

    [Fact]
    public async Task Retencion_EnCero_NoBorraNada()
    {
        await AgregarLecturasAsync(0, 400);

        Assert.Equal(0, await CrearRetencion(0).BorrarAntiguasAsync());

        using var db = _e.Bd.CrearContexto();
        Assert.Equal(2, await db.Lecturas.CountAsync());
    }

    // ---------------- Regreso a Automático ----------------

    private ModoZona ModoZona2 => _e.Cache.ObtenerInstantanea(_zona2)!.Modo;

    private async Task PasarMinutosAsync(int minutos)
    {
        _e.Reloj.Advance(TimeSpan.FromMinutes(minutos));
        await _e.Supervisor.RevisarAsync();
    }

    [Fact]
    public async Task ZonaEnManual_VuelveAAutomaticoAlCumplirElLimite()
    {
        _e.OpcionesReglas.MinutosMaximoModoManual = 30;
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 2));
        await _e.Supervisor.RevisarAsync(); // empieza a contar

        await PasarMinutosAsync(29);
        Assert.Equal(ModoZona.Manual, ModoZona2);

        await PasarMinutosAsync(1);
        Assert.Equal(ModoZona.Automatico, ModoZona2);

        using var db = _e.Bd.CrearContexto();
        Assert.Equal(ModoZona.Automatico, (await db.Zonas.SingleAsync(z => z.Id == _zona2)).Modo);
        var evento = await db.EventosSistema.Where(x => x.Tipo == TipoEvento.CambioModo).OrderBy(x => x.Id).LastAsync();
        Assert.StartsWith("Sistema cambió", evento.Descripcion);
        Assert.Contains("30 min en Manual", evento.Descripcion);
        Assert.Null(evento.UsuarioId);
    }

    [Fact]
    public async Task VolverAPonerManual_EmpiezaLaCuentaDeNuevo()
    {
        _e.OpcionesReglas.MinutosMaximoModoManual = 30;
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 2));
        await _e.Supervisor.RevisarAsync();
        await PasarMinutosAsync(20);

        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Automatico, 2));
        await _e.Supervisor.RevisarAsync();
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 2));
        await _e.Supervisor.RevisarAsync();
        await PasarMinutosAsync(20);

        Assert.Equal(ModoZona.Manual, ModoZona2);
    }

    [Fact]
    public async Task SinLimiteConfigurado_LaZonaSigueEnManual()
    {
        await _e.ConComandosAsync(s => s.CambiarModoAsync(_zona2, ModoZona.Manual, 2));
        await _e.Supervisor.RevisarAsync();

        await PasarMinutosAsync(24 * 60);

        Assert.Equal(ModoZona.Manual, ModoZona2);
    }

    // ---------------- Cuenta demo ----------------

    [Fact]
    public async Task CuentaDemo_NoPuedeCambiarSuContrasena_PeroLosDemasSi()
    {
        using var db = _e.Bd.CrearContexto();
        var opciones = new OpcionesInvernadero { UsuarioDemo = new OpcionesUsuarioDemo { Correo = "Operador@Invernadero.local" } };
        var servicio = new ServicioUsuarios(db, new PasswordHasher<Usuario>(),
            new ServicioEventos(db, _e.Reloj, _e.Cache, _e.Notificador), _e.Reloj, Options.Create(opciones));

        var demo = await servicio.CambiarContrasenaAsync(
            await _e.IdUsuarioAsync("operador@invernadero.local"), "Operador123!", "OtraClave123");
        var admin = await servicio.CambiarContrasenaAsync(
            await _e.IdUsuarioAsync("admin@invernadero.local"), "Admin123!", "OtraClave123");

        Assert.False(demo.Exito);
        Assert.NotNull(await servicio.ValidarCredencialesAsync("operador@invernadero.local", "Operador123!"));
        Assert.True(admin.Exito);
    }
}
