using System.Net;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Pages;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>
/// Seguridad de la aplicación web (RF-01, RF-02, HU-01, HU-02, RNF-10, RNF-11, RNF-12).
/// </summary>
public class SeguridadTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Zonas/Detalle/1")]
    [InlineData("/Admin/Usuarios")]
    public async Task Anonimo_EsRedirigidoAlLogin_RNF10(string url)
    {
        var cliente = AyudaSesion.CrearCliente(fabrica);

        var respuesta = await cliente.GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.StartsWith("/Login", respuesta.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ArchivosEstaticosDelLogin_SeSirvenSinSesion()
    {
        // Regresión: la política global de autorización redirigía CSS y JS a /Login,
        // y la página de inicio de sesión se veía sin estilos y sin scripts.
        var cliente = AyudaSesion.CrearCliente(fabrica);
        var html = await cliente.GetStringAsync("/Login");
        var archivos = System.Text.RegularExpressions.Regex.Matches(html, "(?:href|src)=\"(/[^\"]+\\.(?:css|js))\"")
            .Select(m => m.Groups[1].Value)
            .ToList();

        Assert.Contains(archivos, a => a.Contains("bootstrap.min") && a.EndsWith(".css"));
        Assert.Contains(archivos, a => a.Contains("jquery.min") && a.EndsWith(".js"));
        foreach (var archivo in archivos)
        {
            var respuesta = await cliente.GetAsync(archivo);
            Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"{archivo} respondió {(int)respuesta.StatusCode}");
            var tipo = respuesta.Content.Headers.ContentType?.MediaType;
            Assert.True(tipo is "text/css" or "text/javascript" or "application/javascript", $"{archivo} llegó como {tipo}");
        }
    }

    [Fact]
    public async Task LoginCorrecto_EntraAlPanel_HU01()
    {
        var cliente = AyudaSesion.CrearCliente(fabrica);

        var respuesta = await AyudaSesion.IniciarSesionAsync(cliente, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal("/", respuesta.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task CorreoConMayusculas_TambienEntra()
    {
        var cliente = AyudaSesion.CrearCliente(fabrica);

        var respuesta = await AyudaSesion.IniciarSesionAsync(cliente, "  ADMIN@Invernadero.local ", AyudaSesion.ContrasenaAdmin);

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    [Theory]
    [InlineData(AyudaSesion.CorreoAdmin, "ContrasenaMala1")]
    [InlineData("nadie@invernadero.local", "Admin123!")]
    public async Task CredencialesInvalidas_MuestranMensajeGenerico_HU01(string correo, string contrasena)
    {
        var cliente = AyudaSesion.CrearCliente(fabrica);

        var respuesta = await AyudaSesion.IniciarSesionAsync(cliente, correo, contrasena);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode); // se queda en el login
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Contains(LoginModel.MensajeCredencialesInvalidas, html);
    }

    [Fact]
    public async Task UsuarioDesactivado_NoPuedeIniciarSesion_HU01_RN21()
    {
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            var usuario = new Usuario
            {
                Nombre = "Inactivo",
                Correo = "inactivo@invernadero.local",
                Rol = Rol.Operador,
                Activo = false,
                FechaCreacionUtc = DateTime.UtcNow
            };
            usuario.HashContrasena = new PasswordHasher<Usuario>().HashPassword(usuario, "Inactivo123!");
            db.Usuarios.Add(usuario);
            await db.SaveChangesAsync();
        }
        var cliente = AyudaSesion.CrearCliente(fabrica);

        var respuesta = await AyudaSesion.IniciarSesionAsync(cliente, "inactivo@invernadero.local", "Inactivo123!");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(LoginModel.MensajeCredencialesInvalidas, await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OperadorEnPaginaDeAdmin_Recibe403_RNF11()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/Admin/Usuarios");

        // La cookie redirige a /AccesoDenegado, que responde 403.
        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.StartsWith("/AccesoDenegado", respuesta.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
        var denegado = await cliente.GetAsync(respuesta.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, denegado.StatusCode);
    }

    [Fact]
    public async Task OperadorNoPuedeEnviarFormulariosDeAdmin_RNF11()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var token = await AyudaSesion.ObtenerTokenAsync(cliente, "/");

        // Aunque tenga un token válido, el servidor no deja al Operador desactivar usuarios.
        var respuesta = await cliente.PostAsync("/Admin/Usuarios?handler=CambiarEstado&id=1&activo=false",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.StartsWith("/AccesoDenegado", respuesta.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AdminAbrePaginasDeAdmin_YVeSusEnlaces_RF02()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        var html = await cliente.GetStringAsync("/");

        Assert.Contains("/Admin/Usuarios", html);
        Assert.Contains("/Admin/ZonasPerfiles", html);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Admin/Usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Admin/Usuarios/Editar")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Admin/ZonasPerfiles")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Admin/ZonasPerfiles/Zona")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/Admin/ZonasPerfiles/Perfil")).StatusCode);
    }

    [Fact]
    public async Task AdminCreaUsuarioDesdeLaWeb_YEsePuedeEntrar_HU03()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/Usuarios/Editar", new()
        {
            ["Entrada.Nombre"] = "Beatriz",
            ["Entrada.Correo"] = "beatriz@invernadero.local",
            ["Entrada.Rol"] = "Operador",
            ["Entrada.Contrasena"] = "Beatriz123"
        });

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("beatriz@invernadero.local", await admin.GetStringAsync("/Admin/Usuarios"));
        await AyudaSesion.ClienteConSesionAsync(fabrica, "beatriz@invernadero.local", "Beatriz123");
    }

    [Fact]
    public async Task OperadorNoVeEnlacesDeAdmin_RF02()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/");

        Assert.DoesNotContain("Usuarios", html);
        Assert.Contains("Cerrar sesión", html);
    }

    [Fact]
    public async Task PostSinTokenAntiforgery_EsRechazado_RNF12()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.PostAsync("/Logout", new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task CerrarSesion_VuelveAPedirLogin_HU02()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var salida = await AyudaSesion.EnviarFormularioAsync(cliente, "/", [], "/Logout");

        Assert.Equal(HttpStatusCode.Redirect, salida.StatusCode);
        Assert.Equal("/Login", salida.Headers.Location!.OriginalString);
        var despues = await cliente.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, despues.StatusCode);
        Assert.StartsWith("/Login", despues.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PaginasAutenticadas_NoSeGuardanEnCache_HU02()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/");

        Assert.True(respuesta.Headers.CacheControl?.NoStore, "Falta Cache-Control: no-store");
    }
}
