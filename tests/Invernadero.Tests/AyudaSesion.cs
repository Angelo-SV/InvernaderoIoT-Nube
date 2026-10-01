using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Ayudas para las pruebas web: crear un cliente, leer el token antiforgery de un formulario
/// e iniciar sesión como lo haría un navegador.
/// </summary>
public static partial class AyudaSesion
{
    public const string CorreoAdmin = "admin@invernadero.local";
    public const string ContrasenaAdmin = "Admin123!";
    public const string CorreoOperador = "operador@invernadero.local";
    public const string ContrasenaOperador = "Operador123!";

    /// <summary>Cliente que guarda cookies y NO sigue redirecciones (para poder revisarlas).</summary>
    public static HttpClient CrearCliente(FabricaWebPruebas fabrica) =>
        fabrica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>Abre una página y devuelve el token antiforgery de su formulario.</summary>
    public static async Task<string> ObtenerTokenAsync(HttpClient cliente, string url)
    {
        var html = await cliente.GetStringAsync(url);
        var coincidencia = TokenRegex().Match(html);
        Assert.True(coincidencia.Success, $"La página {url} no tiene token antiforgery.");
        return coincidencia.Groups[1].Value;
    }

    /// <summary>Envía un formulario con su token antiforgery.</summary>
    public static async Task<HttpResponseMessage> EnviarFormularioAsync(
        HttpClient cliente, string urlFormulario, Dictionary<string, string> campos, string? urlDestino = null)
    {
        var token = await ObtenerTokenAsync(cliente, urlFormulario);
        campos["__RequestVerificationToken"] = token;
        return await cliente.PostAsync(urlDestino ?? urlFormulario, new FormUrlEncodedContent(campos));
    }

    public static Task<HttpResponseMessage> IniciarSesionAsync(HttpClient cliente, string correo, string contrasena) =>
        EnviarFormularioAsync(cliente, "/Login", new()
        {
            ["Entrada.Correo"] = correo,
            ["Entrada.Contrasena"] = contrasena
        });

    /// <summary>Crea un cliente con la sesión ya iniciada.</summary>
    public static async Task<HttpClient> ClienteConSesionAsync(FabricaWebPruebas fabrica, string correo, string contrasena)
    {
        var cliente = CrearCliente(fabrica);
        var respuesta = await IniciarSesionAsync(cliente, correo, contrasena);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, respuesta.StatusCode);
        return cliente;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
