using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Mqtt;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using MQTTnet;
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

// MQTT: un solo cliente compartido por la ingesta y la publicación de comandos.
builder.Services.AddSingleton<IMqttClient>(_ => new MqttClientFactory().CreateMqttClient());
builder.Services.AddSingleton<ServicioPublicacionMqtt>();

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

builder.Services.AddRazorPages();

var app = builder.Build();

// Aplica migraciones, activa WAL y carga los datos iniciales antes de atender solicitudes.
await InicializadorBaseDatos.InicializarAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

await app.RunAsync();

// Permite que las pruebas de integración (WebApplicationFactory) accedan a esta clase.
public partial class Program;
