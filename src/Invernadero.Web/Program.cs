using Invernadero.Web.Configuracion;

var builder = WebApplication.CreateBuilder(args);

// Opciones fuertemente tipadas leídas de appsettings.json (secciones Mqtt, Reglas e Invernadero).
builder.Services.Configure<OpcionesMqtt>(builder.Configuration.GetSection(OpcionesMqtt.Seccion));
builder.Services.Configure<OpcionesReglas>(builder.Configuration.GetSection(OpcionesReglas.Seccion));
builder.Services.Configure<OpcionesInvernadero>(builder.Configuration.GetSection(OpcionesInvernadero.Seccion));

builder.Services.AddRazorPages();

var app = builder.Build();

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

app.Run();

// Permite que las pruebas de integración (WebApplicationFactory) accedan a esta clase.
public partial class Program;
