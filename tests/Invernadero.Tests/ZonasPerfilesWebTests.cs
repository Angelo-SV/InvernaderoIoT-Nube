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

    [Fact]
    public async Task Operador_NoPuedeAbrirZonasYPerfiles_RNF11()
    {
        var operador = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await operador.GetAsync("/Admin/ZonasPerfiles/Perfil");

        Assert.StartsWith("/AccesoDenegado", respuesta.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }
}
