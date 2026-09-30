using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Microsoft.EntityFrameworkCore;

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
