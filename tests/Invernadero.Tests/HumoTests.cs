using Invernadero.Web.Configuracion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Invernadero.Tests;

/// <summary>
/// Pruebas de humo: la aplicación arranca, responde en español
/// y lee la configuración de appsettings.json.
/// </summary>
public class HumoTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    [Fact]
    public async Task PaginaDeInicio_RespondeEnEspanol_ConSesion()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/");

        respuesta.EnsureSuccessStatusCode();
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("lang=\"es\"", html);
        Assert.Contains("Panel del invernadero", html);
    }

    [Fact]
    public async Task PaginaDiagnostico_MuestraLasZonasIniciales_Fase1()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/Diagnostico");

        Assert.Contains("esp32-zona1", html);
        Assert.Contains("sim-zona2", html);
        Assert.Contains("sim-zona3", html);
    }

    [Fact]
    public void Configuracion_SeLeeDeAppsettings_Fase0()
    {
        var reglas = fabrica.Services.GetRequiredService<IOptions<OpcionesReglas>>().Value;
        var mqtt = fabrica.Services.GetRequiredService<IOptions<OpcionesMqtt>>().Value;

        Assert.Equal(new TimeOnly(6, 0), reglas.HoraInicioLuz);
        Assert.Equal(new TimeOnly(18, 0), reglas.HoraFinLuz);
        Assert.Equal(10, reglas.DuracionMaximaRiegoManualMin);
        Assert.Equal("fidelitas-sc935-invernadero", mqtt.PrefijoTopics);
    }
}
