using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages;

/// <summary>
/// Base de las páginas que muestran tarjetas de zona con controles (Panel y Detalle de zona).
/// Tiene los dos handlers que llama panel.js con fetch (ESPECIFICACION_TECNICA.md §7):
/// - POST ?handler=Comando → encender o apagar un actuador (RF-26, RF-28, HU-10);
/// - POST ?handler=Modo → cambiar entre Automático y Manual (RF-27, HU-11).
/// Razor Pages valida el token antiforgery de todo POST (RNF-12) y la política global exige sesión
/// (RNF-10). Los pueden usar el Operador y el Administrador (RN-20).
/// Responden JSON { ok, mensaje }.
/// </summary>
public abstract class PaginaConControles(ServicioComandos comandos) : PageModel
{
    public async Task<IActionResult> OnPostComandoAsync(int zonaId, string? actuador, string? accion)
    {
        if (!Enum.TryParse<TipoActuador>(actuador, out var tipo) || !Enum.IsDefined(tipo))
        {
            return Rechazo("El actuador no es válido.");
        }

        bool encender;
        switch (accion)
        {
            case "encender": encender = true; break;
            case "apagar": encender = false; break;
            default: return Rechazo("La acción no es válida.");
        }

        var resultado = await comandos.EnviarAsync(zonaId, tipo, encender, OrigenAccion.Manual, usuarioId: User.ObtenerUsuarioId());
        return Respuesta(resultado, "Comando enviado. Esperando la confirmación del dispositivo…");
    }

    public async Task<IActionResult> OnPostModoAsync(int zonaId, string? modo)
    {
        if (!Enum.TryParse<ModoZona>(modo, out var nuevoModo) || !Enum.IsDefined(nuevoModo))
        {
            return Rechazo("El modo no es válido.");
        }

        var resultado = await comandos.CambiarModoAsync(zonaId, nuevoModo, User.ObtenerUsuarioId());
        return Respuesta(resultado, $"Modo cambiado a {TextosInterfaz.Modo(nuevoModo)}.");
    }

    private static JsonResult Respuesta(ResultadoOperacion resultado, string mensajeExito) =>
        new(new { ok = resultado.Exito, mensaje = resultado.Exito ? mensajeExito : resultado.Error });

    /// <summary>Datos mal formados (no deberían llegar desde la página): 400 con mensaje en español.</summary>
    private static JsonResult Rechazo(string mensaje) =>
        new(new { ok = false, mensaje }) { StatusCode = StatusCodes.Status400BadRequest };
}
