using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Hubs;
using Invernadero.Web.Mqtt;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;
using MQTTnet;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);

// Opciones fuertemente tipadas leídas de appsettings.json (secciones Mqtt, Reglas e Invernadero).
builder.Services.Configure<OpcionesMqtt>(builder.Configuration.GetSection(OpcionesMqtt.Seccion));
builder.Services.Configure<OpcionesReglas>(builder.Configuration.GetSection(OpcionesReglas.Seccion));
builder.Services.Configure<OpcionesInvernadero>(builder.Configuration.GetSection(OpcionesInvernadero.Seccion));

// Reloj del sistema. Se inyecta para poder simular el tiempo en las pruebas.
builder.Services.AddSingleton(TimeProvider.System);

// Base de datos SQLite con EF Core.
builder.Services.AddDbContext<InvernaderoDbContext>(opciones =>
    opciones.UseSqlite(builder.Configuration.GetConnectionString("Invernadero")));

// Conversión de fechas UTC a hora de Costa Rica para la interfaz (RNF-19).
builder.Services.AddSingleton<HoraCostaRica>();

// Estado vivo de las zonas en memoria (§5.1).
builder.Services.AddSingleton<EstadoZonasCache>();

// Tiempo real con SignalR: el servidor envía los cambios al navegador (RF-21, §5.7).
builder.Services.AddSignalR();
builder.Services.AddSingleton<INotificadorTiempoReal, NotificadorTiempoReal>();

// MQTT: un solo cliente compartido por la ingesta y la publicación de comandos.
builder.Services.AddSingleton<IMqttClient>(_ => new MqttClientFactory().CreateMqttClient());
builder.Services.AddSingleton<IPublicadorComandos, ServicioPublicacionMqtt>();

// Cola interna entre la recepción MQTT y el procesamiento (RNF-07).
// Acotada a 1000 mensajes: si se llena, se descarta el más viejo en vez de bloquear.
builder.Services.AddSingleton(Channel.CreateBounded<MensajeEntrante>(new BoundedChannelOptions(1000)
{
    FullMode = BoundedChannelFullMode.DropOldest,
    SingleReader = true
}));

// Servicios en segundo plano.
builder.Services.AddHostedService<IngestaMqttService>();
builder.Services.AddSingleton<ProcesadorMensajesService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ProcesadorMensajesService>());
builder.Services.AddHostedService<SupervisorService>();
builder.Services.AddHostedService<RetencionLecturasService>();

// Modo demo: la propia web simula los dispositivos (solo si Demo:Activo = true, CLAUDE.md §11).
var seccionDemo = builder.Configuration.GetSection(OpcionesDemo.Seccion);
builder.Services.Configure<OpcionesDemo>(seccionDemo);
if (seccionDemo.GetValue<bool>(nameof(OpcionesDemo.Activo)))
{
    builder.Services.AddHostedService<SimuladorDemoService>();
}

// ----- Seguridad (RNF-09 a RNF-13, ESPECIFICACION_TECNICA.md §6) -----

// Contraseñas con hash (RNF-09) y servicios de usuarios y bitácora.
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<ServicioUsuarios>();
builder.Services.AddScoped<ServicioEventos>();
builder.Services.AddScoped<ServicioZonasPerfiles>();
builder.Services.AddScoped<ConsultaEventos>();
builder.Services.AddScoped<ServicioHistorial>();
builder.Services.AddScoped<ServicioComandos>();
builder.Services.AddScoped<ServicioAlertas>();
builder.Services.AddScoped<ServicioReportes>();
builder.Services.AddScoped<ServicioRiegosProgramados>();

// Sesión con cookie (sin ASP.NET Core Identity).
var minutosSesion = builder.Configuration.GetSection(OpcionesInvernadero.Seccion).Get<OpcionesInvernadero>()?.MinutosSesion ?? 30;
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.LoginPath = "/Login";
        opciones.AccessDeniedPath = "/AccesoDenegado";
        opciones.ExpireTimeSpan = TimeSpan.FromMinutes(minutosSesion);
        opciones.SlidingExpiration = true;
        opciones.Cookie.Name = "Invernadero.Sesion";
        opciones.Cookie.HttpOnly = true;
        opciones.Cookie.SameSite = SameSiteMode.Strict;
        // En cada solicitud se confirma que el usuario siga activo y con el mismo rol.
        opciones.Events.OnValidatePrincipal = ValidacionSesion.ValidarAsync;
    });

builder.Services.AddAuthorization(opciones =>
{
    // Todas las páginas exigen sesión, salvo las marcadas como anónimas (RNF-10).
    opciones.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    opciones.AddPolicy("SoloAdministrador", politica => politica.RequireRole(nameof(Rol.Administrador)));
});

builder.Services.AddRazorPages(opciones =>
    {
        // La carpeta /Admin solo la abre el Administrador, validado en el servidor (RN-20, RNF-11).
        opciones.Conventions.AuthorizeFolder("/Admin", "SoloAdministrador");
        opciones.Conventions.AllowAnonymousToPage("/Login");
        opciones.Conventions.AllowAnonymousToPage("/AccesoDenegado");
        opciones.Conventions.AllowAnonymousToPage("/Error");

        // Ninguna página se guarda en caché: al cerrar sesión, "atrás" no muestra datos (HU-02.2).
        opciones.Conventions.ConfigureFilter(new ResponseCacheAttribute
        {
            NoStore = true,
            Location = ResponseCacheLocation.None
        });
    })
    .AddMvcOptions(CulturaYMensajes.TraducirMensajes);

// Las letras del español (tildes, ñ, °) se escriben tal cual en el HTML en vez de "&#xF1;".
builder.Services.Configure<WebEncoderOptions>(opciones =>
    opciones.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.BasicLatin, UnicodeRanges.Latin1Supplement));

// Proxy de Azure (CLAUDE.md §11): Azure recibe el HTTPS y le pasa la solicitud a la app por HTTP,
// avisando en los encabezados X-Forwarded-Proto / X-Forwarded-For cómo llegó realmente.
// Sin leerlos, la app creería que todo es HTTP y UseHttpsRedirection redirigiría en ciclo.
// Se limpian las listas de proxies conocidos porque en App Service la app solo es alcanzable
// a través del proxy de Azure, cuya dirección no es fija.
builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    opciones.KnownIPNetworks.Clear();
    opciones.KnownProxies.Clear();
});

var app = builder.Build();

// Aplica migraciones, fija el modo de SQLite y carga los datos iniciales antes de atender solicitudes.
await InicializadorBaseDatos.InicializarAsync(app.Services);

// Deja constancia de la zona horaria usada (RNF-19); en Azure Linux debe decir "America/Costa_Rica".
app.Logger.LogInformation("Zona horaria para mostrar fechas: {Zona}", app.Services.GetRequiredService<HoraCostaRica>().IdZona);

// Debe ir primero: el resto del pipeline (HTTPS, cookies, enlaces) usa el esquema ya corregido.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    // En Desarrollo se trabaja con http://localhost:5209; fuera de él se exige HTTPS.
    app.UseHttpsRedirection();
}

// Errores como 404 (dirección inexistente) muestran la página de error en español (RNF-02).
app.UseStatusCodePagesWithReExecute("/Error", "?codigo={0}");

// Español de Costa Rica con punto decimal para toda la aplicación (RNF-02).
var cultura = CulturaYMensajes.CrearCultura();
app.UseRequestLocalization(opciones =>
{
    opciones.DefaultRequestCulture = new RequestCulture(cultura);
    opciones.SupportedCultures = [cultura];
    opciones.SupportedUICultures = [cultura];
    opciones.RequestCultureProviders.Clear(); // siempre la misma cultura, sin importar el navegador
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Los archivos estáticos (CSS, JS, íconos) son públicos: la página de Login los necesita antes de
// iniciar sesión. Sin esto, la política global de autorización los redirigiría a /Login.
app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages()
   .WithStaticAssets();
app.MapHub<InvernaderoHub>("/hubs/invernadero");

await app.RunAsync();

// Permite que las pruebas de integración (WebApplicationFactory) accedan a esta clase.
public partial class Program;
