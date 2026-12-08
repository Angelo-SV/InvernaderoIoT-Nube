using System.Net;
using System.Text.Json;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Mqtt;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>
/// Controles desde el navegador: botones de actuadores y modo (RF-26, RF-27, HU-10, HU-11, RNF-10, RNF-12).
/// La web de prueba no tiene broker MQTT, así que un comando con la zona En línea falla con "sin broker" (S2).
/// </summary>
public class ControlWebTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    private async Task<int> IdZonaAsync(string dispositivo)
    {
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        return (await db.Zonas.SingleAsync(z => z.DispositivoId == dispositivo)).Id;
    }

    /// <summary>POST como lo hace panel.js: token en la cabecera RequestVerificationToken.</summary>
    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente, string url, Dictionary<string, string> campos, bool conToken = true)
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(campos) };
        if (conToken)
        {
            solicitud.Headers.Add("RequestVerificationToken", await AyudaSesion.ObtenerTokenAsync(cliente, "/"));
        }
        return await cliente.SendAsync(solicitud);
    }

    private static async Task<(bool Ok, string Mensaje)> LeerJsonAsync(HttpResponseMessage respuesta)
    {
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        return (json.RootElement.GetProperty("ok").GetBoolean(), json.RootElement.GetProperty("mensaje").GetString()!);
    }

    [Fact]
    public async Task Panel_MuestraBotonesEInterruptorDeModo_HU10_HU11()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/");

        Assert.Contains("data-control=\"actuador\"", html);
        Assert.Contains("data-control=\"modo\"", html);
        Assert.Contains("Encender", html);
        Assert.Contains("__RequestVerificationToken", html);
    }

    [Fact]
    public async Task Comando_SinToken_EsRechazado_RNF12()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var zona = await IdZonaAsync("sim-zona2");

        var respuesta = await PostAsync(cliente, "/?handler=Comando",
            new() { ["zonaId"] = zona.ToString(), ["actuador"] = "Riego", ["accion"] = "encender" }, conToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Comando_Anonimo_VaAlLogin_RNF10()
    {
        var anonimo = AyudaSesion.CrearCliente(fabrica);

        var respuesta = await anonimo.PostAsync("/?handler=Comando", new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.NotEqual(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Comando_ConLaZonaSinDatos_DevuelveElError_HU10()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var zona = await IdZonaAsync("sim-zona3");

        var respuesta = await PostAsync(cliente, "/?handler=Comando",
            new() { ["zonaId"] = zona.ToString(), ["actuador"] = "Riego", ["accion"] = "encender" });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var (ok, mensaje) = await LeerJsonAsync(respuesta);
        Assert.False(ok);
        Assert.Contains("no está en línea", mensaje);
    }

    [Fact]
    public async Task Comando_ConLaZonaEnLineaPeroSinBroker_DevuelveElError_S2()
    {
        // Una lectura deja la Zona 2 En línea (la web de prueba no está conectada al broker).
        var procesador = fabrica.Services.GetRequiredService<ProcesadorMensajesService>();
        await procesador.ProcesarAsync(new MensajeEntrante("fidelitas-sc935-invernadero-nube/sim-zona2/lecturas",
            """{"dispositivoId":"sim-zona2","temperatura":20,"humedadAire":70,"humedadSuelo":60,"luz":800}""", DateTime.UtcNow));
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var zona = await IdZonaAsync("sim-zona2");

        var respuesta = await PostAsync(cliente, "/?handler=Comando",
            new() { ["zonaId"] = zona.ToString(), ["actuador"] = "Ventilacion", ["accion"] = "encender" });

        var (ok, mensaje) = await LeerJsonAsync(respuesta);
        Assert.False(ok);
        Assert.Contains("broker", mensaje);
    }

    [Theory]
    [InlineData("Bomba", "encender")]
    [InlineData("Riego", "prender")]
    [InlineData("99", "encender")]
    public async Task Comando_ConDatosInvalidos_Responde400(string actuador, string accion)
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await PostAsync(cliente, "/?handler=Comando",
            new() { ["zonaId"] = "1", ["actuador"] = actuador, ["accion"] = accion });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Modo_SeCambiaDesdeElDetalle_YSeGuardaEnLaBd_HU11()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var zona = await IdZonaAsync("esp32-zona1");

        var respuesta = await PostAsync(cliente, $"/Zonas/Detalle/{zona}?handler=Modo",
            new() { ["zonaId"] = zona.ToString(), ["modo"] = "Manual" });

        var (ok, _) = await LeerJsonAsync(respuesta);
        Assert.True(ok);
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            Assert.Equal(ModoZona.Manual, (await db.Zonas.SingleAsync(z => z.Id == zona)).Modo); // HU-11.3
            Assert.True(await db.EventosSistema.AnyAsync(e => e.Tipo == TipoEvento.CambioModo && e.ZonaId == zona));
        }
        Assert.Equal(ModoZona.Manual, fabrica.Services.GetRequiredService<EstadoZonasCache>().ObtenerInstantanea(zona)!.Modo);

        // Se deja como estaba para las demás pruebas de esta clase.
        await PostAsync(cliente, "/?handler=Modo", new() { ["zonaId"] = zona.ToString(), ["modo"] = "Automatico" });
    }
}
