using System.Net;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

    /// <summary>Cliente que ya entra por HTTPS (como el navegador en Azure) y guarda cookies.</summary>
    private HttpClient CrearClienteHttps() => _fabrica.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost")
    });

    [Fact]
    public async Task SoloExistenElAdminYElUsuarioDemo()
    {
        using var scope = _fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();

        var usuarios = await db.Usuarios.OrderBy(u => u.Id).Select(u => new { u.Correo, u.Rol }).ToListAsync();

        Assert.Equal(2, usuarios.Count);
        Assert.Equal(("admin@invernadero.local", Rol.Administrador), (usuarios[0].Correo, usuarios[0].Rol));
        Assert.Equal(("demo@invernadero.local", Rol.Operador), (usuarios[1].Correo, usuarios[1].Rol));
    }

    [Theory]
    [InlineData("admin@invernadero.local", ContrasenaAdminPrueba, true)]
    [InlineData("demo@invernadero.local", "DemoInvernadero2026", true)]
    [InlineData("admin@invernadero.local", "Admin123!", false)]          // contraseña conocida de desarrollo
    [InlineData("operador@invernadero.local", "Operador123!", false)]    // usuario de desarrollo: no existe
    public async Task InicioDeSesionEnProduction(string correo, string contrasena, bool debeEntrar)
    {
        var respuesta = await AyudaSesion.IniciarSesionAsync(CrearClienteHttps(), correo, contrasena);

        Assert.Equal(debeEntrar ? HttpStatusCode.Redirect : HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("corta")]
    public void SinContrasenaDeAdminValida_NoArranca(string? contrasena)
    {
        var opciones = new OpcionesInvernadero { ContrasenaAdminInicial = contrasena };

        var error = Assert.Throws<InvalidOperationException>(() =>
            InicializadorBaseDatos.UsuariosIniciales(esDesarrollo: false, opciones));
        Assert.Contains("Invernadero__ContrasenaAdminInicial", error.Message);
    }

    [Fact]
    public void EnDevelopmentSeUsanLosUsuariosDeSiempre()
    {
        var usuarios = InicializadorBaseDatos.UsuariosIniciales(esDesarrollo: true, new OpcionesInvernadero());

        Assert.Equal(["admin@invernadero.local", "operador@invernadero.local"], usuarios.Select(u => u.Correo));
    }
}
