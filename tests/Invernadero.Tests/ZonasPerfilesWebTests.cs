using System.Net;
using Invernadero.Web.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>Pantalla "Zonas y perfiles" desde el navegador (RF-06 a RF-12).</summary>
public class ZonasPerfilesWebTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    private static Dictionary<string, string> CamposPerfil(string nombre, string tempMin, string tempMax) => new()
    {
        ["Entrada.Nombre"] = nombre,
        ["Entrada.TempMin"] = tempMin,
        ["Entrada.TempMax"] = tempMax,
        ["Entrada.HumAireMin"] = "55",
        ["Entrada.HumAireMax"] = "85",
        ["Entrada.HumSueloMin"] = "40",
        ["Entrada.HumSueloMax"] = "75",
        ["Entrada.LuzMin"] = "500",
        ["Entrada.LuzMax"] = "20000",
        ["Entrada.DuracionRiegoMin"] = "2",
        ["Entrada.EsperaRiegoMin"] = "15"
    };

    [Fact]
    public async Task CrearPerfil_ConDecimalesConPunto_SeGuardaBien()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles/Perfil",
            CamposPerfil("Albahaca", "18.5", "27.5"));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        var albahaca = await db.PerfilesCultivo.SingleAsync(p => p.Nombre == "Albahaca");
        Assert.Equal(18.5, albahaca.TempMin);
        Assert.Equal(27.5, albahaca.TempMax);
    }

    [Fact]
    public async Task CrearPerfil_ConMinimoMayorQueMaximo_MuestraErrorEnEspanol_HU06()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles/Perfil",
            CamposPerfil("Pepino", "30", "20"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode); // se queda en el formulario
        Assert.Contains("La temperatura máxima debe ser mayor que la mínima.", await respuesta.Content.ReadAsStringAsync());
    }

    private async Task<int> IdPerfilAsync(string nombre)
    {
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        return (await db.PerfilesCultivo.SingleAsync(p => p.Nombre == nombre)).Id;
    }

    private async Task<Dictionary<string, string>> CamposZonaAsync(string nombre, string dispositivo) => new()
    {
        ["Entrada.Nombre"] = nombre,
        ["Entrada.Descripcion"] = "Creada en prueba",
        ["Entrada.DispositivoId"] = dispositivo,
        ["Entrada.PerfilCultivoId"] = (await IdPerfilAsync("Lechuga")).ToString(),
        ["Entrada.CaudalLitrosPorMinuto"] = "2.5"
    };

    [Fact]
    public async Task CrearZona_DesdeElFormulario_ApareceEnLaListaYEnElPanel_HU05()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles/Zona",
            await CamposZonaAsync("Zona Web", "sim-web"));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Contains("sim-web", await admin.GetStringAsync("/Admin/ZonasPerfiles"));
        Assert.Contains("<code>sim-web</code>", await admin.GetStringAsync("/")); // ya tiene su tarjeta en el panel
    }

    [Fact]
    public async Task CrearZona_ConNombreRepetido_MuestraError_HU05()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles/Zona",
            await CamposZonaAsync("Zona 2 · Lechuga", "otro-dispositivo"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Ya existe una zona con ese nombre.", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CrearZona_SinPerfil_MuestraError_HU07()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);
        var campos = await CamposZonaAsync("Zona Sin Perfil", "sim-sinperfil");
        campos["Entrada.PerfilCultivoId"] = "";

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles/Zona", campos);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("Seleccione un perfil de cultivo.", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DesactivarZona_DesdeLaLista_LaQuitaDelPanel_RF08()
    {
        var admin = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoAdmin, AyudaSesion.ContrasenaAdmin);
        await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles/Zona", await CamposZonaAsync("Zona Temporal", "sim-temporal"));
        int idZona;
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            idZona = (await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-temporal")).Id;
        }

        var respuesta = await AyudaSesion.EnviarFormularioAsync(admin, "/Admin/ZonasPerfiles", [],
            $"/Admin/ZonasPerfiles?handler=CambiarEstadoZona&id={idZona}&activa=false");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        // La tarjeta ya no está (el nombre sí puede aparecer en "Últimos eventos").
        Assert.DoesNotContain("<code>sim-temporal</code>", await admin.GetStringAsync("/"));
        Assert.Contains("Inactiva", await admin.GetStringAsync("/Admin/ZonasPerfiles"));
    }

    [Fact]
    public async Task Operador_NoPuedeAbrirZonasYPerfiles_RNF11()
    {
        var operador = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await operador.GetAsync("/Admin/ZonasPerfiles/Perfil");

        Assert.StartsWith("/AccesoDenegado", respuesta.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }
}
