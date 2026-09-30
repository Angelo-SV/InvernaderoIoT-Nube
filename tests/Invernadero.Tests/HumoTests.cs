using Invernadero.Web.Configuracion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Invernadero.Tests;

/// <summary>
/// Pruebas de humo de la Fase 0: la aplicaciÃ³n arranca, responde en espaÃ±ol
/// y lee la configuraciÃ³n de appsettings.json.
/// </summary>
public class HumoTests : IClassFixture<FabricaWebPruebas>
{
    private readonly FabricaWebPruebas _fabrica;

    public HumoTests(FabricaWebPruebas fabrica)
    {
        _fabrica = fabrica;
    }

    [Fact]
    public async Task PaginaDeInicio_RespondeEnEspanol_Fase0()
    {
        var cliente = _fabrica.CreateClient();

        var respuesta = await cliente.GetAsync("/");

        respuesta.EnsureSuccessStatusCode();
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains("lang=\"es\"", html);
        Assert.Contains("Panel del invernadero", html);
    }

    [Fact]
    public async Task PaginaDiagnostico_MuestraLasZonasIniciales_Fase1()
    {
        var cliente = _fabrica.CreateClient();

        var html = await cliente.GetStringAsync("/Diagnostico");

        Assert.Contains("esp32-zona1", html);
        Assert.Contains("sim-zona2", html);
        Assert.Contains("sim-zona3", html);
    }

    [Fact]
    public void Configuracion_SeLeeDeAppsettings_Fase0()
    {
        var reglas = _fabrica.Services.GetRequiredService<IOptions<OpcionesReglas>>().Value;
        var mqtt = _fabrica.Services.GetRequiredService<IOptions<OpcionesMqtt>>().Value;

        Assert.Equal(new TimeOnly(6, 0), reglas.HoraInicioLuz);
        Assert.Equal(new TimeOnly(18, 0), reglas.HoraFinLuz);
        Assert.Equal(10, reglas.DuracionMaximaRiegoManualMin);
        Assert.Equal("fidelitas-sc935-invernadero", mqtt.PrefijoTopics);
    }
}
