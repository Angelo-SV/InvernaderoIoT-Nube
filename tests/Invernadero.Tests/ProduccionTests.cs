using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Versión publicada (CLAUDE.md §11): la app en ambiente Production, como corre en Azure.
/// </summary>
public class ProduccionTests : IDisposable
{
    /// <summary>Contraseña de prueba para el admin de Production (solo existe dentro de esta prueba).</summary>
    public const string ContrasenaAdminPrueba = "PruebaAdmin-2026!";

    private readonly FabricaWebPruebas _base = new();
    private readonly WebApplicationFactory<Program> _fabrica;

    public ProduccionTests()
    {
        _fabrica = _base.WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Production");
            b.UseSetting("Invernadero:ContrasenaAdminInicial", ContrasenaAdminPrueba);
            b.UseSetting("https_port", "443"); // en Azure el HTTPS público es el 443
        });
    }

    public void Dispose()
    {
        _fabrica.Dispose();
        _base.Dispose();
    }

    private HttpClient CrearCliente() =>
        _fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task SinProxy_HttpSeRedirigeAHttps()
    {
        var respuesta = await CrearCliente().GetAsync("/Login");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, respuesta.StatusCode);
        Assert.Equal("https", respuesta.Headers.Location!.Scheme);
    }

    [Fact]
    public async Task DetrasDelProxyHttps_NoHayRedireccionEnCiclo()
    {
        var solicitud = new HttpRequestMessage(HttpMethod.Get, "/Login");
        solicitud.Headers.Add("X-Forwarded-Proto", "https");
        solicitud.Headers.Add("X-Forwarded-For", "203.0.113.10");

        var respuesta = await CrearCliente().SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }
}
