using System.Threading.Channels;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Mqtt;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Arma todos los servicios de la web sin MQTT real ni navegador, para probar comandos, reglas y supervisor:
/// BD SQLite en memoria con los datos iniciales, caché real, reloj simulado, publicador y notificador falsos.
/// </summary>
public sealed class EntornoComandos : IAsyncDisposable
{
    public const string Prefijo = "fidelitas-sc935-invernadero";

    public BaseDatosEnMemoria Bd { get; } = new();
    public EstadoZonasCache Cache { get; } = new();
    public NotificadorFalso Notificador { get; } = new();
    public PublicadorFalso Publicador { get; } = new();
    public FakeTimeProvider Reloj { get; } = new(new DateTimeOffset(2026, 9, 30, 18, 0, 0, TimeSpan.Zero)); // 12:00 en Costa Rica
    public OpcionesReglas OpcionesReglas { get; } = new();
    public ServiceProvider Servicios { get; private set; } = null!;
    public ProcesadorMensajesService Procesador { get; private set; } = null!;
    public SupervisorService Supervisor { get; private set; } = null!;

    public static async Task<EntornoComandos> CrearAsync()
    {
        var entorno = new EntornoComandos();
        await entorno.InicializarAsync();
        return entorno;
    }

    private async Task InicializarAsync()
    {
        var coleccion = new ServiceCollection();
        coleccion.AddScoped(_ => Bd.CrearContexto());
        coleccion.AddSingleton<TimeProvider>(Reloj);
        coleccion.AddSingleton(Cache);
        coleccion.AddSingleton<INotificadorTiempoReal>(Notificador);
        coleccion.AddSingleton<IPublicadorComandos>(Publicador);
        coleccion.AddSingleton(Options.Create(OpcionesReglas));
        coleccion.AddSingleton(Options.Create(new OpcionesMqtt { PrefijoTopics = Prefijo }));
        coleccion.AddSingleton(Options.Create(new OpcionesInvernadero()));
        coleccion.AddSingleton<HoraCostaRica>();
        coleccion.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        coleccion.AddScoped<ServicioEventos>();
        coleccion.AddScoped<ServicioComandos>();
        coleccion.AddScoped<ServicioAlertas>();
        coleccion.AddScoped<ServicioRiegosProgramados>();
        Servicios = coleccion.BuildServiceProvider();

        using (var db = Bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, Reloj);
            await Cache.InicializarAsync(db);
        }

        var scopes = Servicios.GetRequiredService<IServiceScopeFactory>();
        Procesador = ActivatorUtilities.CreateInstance<ProcesadorMensajesService>(Servicios, Channel.CreateUnbounded<MensajeEntrante>(), scopes);
        Supervisor = ActivatorUtilities.CreateInstance<SupervisorService>(Servicios, scopes);
    }

    public async Task<int> IdZonaAsync(string dispositivo)
    {
        using var db = Bd.CrearContexto();
        return (await db.Zonas.SingleAsync(z => z.DispositivoId == dispositivo)).Id;
    }

    public async Task<int> IdUsuarioAsync(string correo)
    {
        using var db = Bd.CrearContexto();
        return (await db.Usuarios.SingleAsync(u => u.Correo == correo)).Id;
    }

    /// <summary>Ejecuta algo con un ServicioComandos nuevo (como hace cada solicitud web).</summary>
    public async Task<T> ConComandosAsync<T>(Func<ServicioComandos, Task<T>> accion)
    {
        using var scope = Servicios.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<ServicioComandos>());
    }

    /// <summary>
    /// Simula una lectura recibida "ahora" según el reloj simulado.
    /// Los valores por defecto están dentro del rango de los 3 perfiles (Tomate, Lechuga y Fresa),
    /// así el motor de reglas no actúa salvo que la prueba lo provoque a propósito.
    /// </summary>
    public Task RecibirLecturaAsync(string dispositivo, double temp = 20, double humAire = 70, double suelo = 60, double luz = 800) =>
        Procesador.ProcesarAsync(new MensajeEntrante($"{Prefijo}/{dispositivo}/lecturas",
            string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $$"""{"dispositivoId":"{{dispositivo}}","temperatura":{{temp}},"humedadAire":{{humAire}},"humedadSuelo":{{suelo}},"luz":{{luz}}}"""),
            Reloj.GetUtcNow().UtcDateTime));

    /// <summary>Simula el estado que publica el dispositivo (con o sin comandoId).</summary>
    public Task RecibirEstadoAsync(string dispositivo, bool riego, bool ventilacion = false, bool iluminacion = false, string? comandoId = null)
    {
        var id = comandoId is null ? "null" : $"\"{comandoId}\"";
        var json = $$"""{"dispositivoId":"{{dispositivo}}","comandoId":{{id}},"riego":{{B(riego)}},"ventilacion":{{B(ventilacion)}},"iluminacion":{{B(iluminacion)}}}""";
        return Procesador.ProcesarAsync(new MensajeEntrante($"{Prefijo}/{dispositivo}/estado", json, Reloj.GetUtcNow().UtcDateTime));
    }

    private static string B(bool valor) => valor ? "true" : "false";

    public async ValueTask DisposeAsync()
    {
        await Servicios.DisposeAsync();
        Bd.Dispose();
    }
}
