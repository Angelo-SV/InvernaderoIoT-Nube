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
    public async Task PaginaDiagnostico_YaNoExiste_Fase3()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/Diagnostico");

        Assert.Equal(System.Net.HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task DireccionInexistente_MuestraPaginaEnEspanol_RNF02()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/no-existe");

        Assert.Equal(System.Net.HttpStatusCode.NotFound, respuesta.StatusCode);
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("Página no encontrada", html);
        Assert.Contains("Volver al panel", html);
    }

    [Fact]
    public async Task DireccionInexistente_SinSesion_LlevaAlLogin_RNF10()
    {
        // Sin sesión no se revela qué direcciones existen: la política global manda al Login.
        var cliente = fabrica.CreateClient(new() { AllowAutoRedirect = false });

        var respuesta = await cliente.GetAsync("/no-existe");

        Assert.Equal(System.Net.HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.StartsWith("/Login", respuesta.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public void Configuracion_SeLeeDeAppsettings_Fase0()
    {
        var reglas = fabrica.Services.GetRequiredService<IOptions<OpcionesReglas>>().Value;
        var mqtt = fabrica.Services.GetRequiredService<IOptions<OpcionesMqtt>>().Value;

        Assert.Equal(new TimeOnly(6, 0), reglas.HoraInicioLuz);
        Assert.Equal(new TimeOnly(18, 0), reglas.HoraFinLuz);
        Assert.Equal(10, reglas.DuracionMaximaRiegoManualMin);
        Assert.Equal("fidelitas-sc935-invernadero-nube", mqtt.PrefijoTopics);
    }
}
