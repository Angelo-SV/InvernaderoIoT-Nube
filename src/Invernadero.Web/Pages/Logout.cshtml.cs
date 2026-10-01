using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages;

/// <summary>
/// Cierre de sesión (RF-01, HU-02). Solo por POST con token antiforgery (RNF-12),
/// para que un enlace externo no pueda cerrar la sesión de nadie.
/// </summary>
public class LogoutModel(ServicioEventos eventos) : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync()
    {
        var usuarioId = User.ObtenerUsuarioId();
        if (usuarioId is not null)
        {
            await eventos.RegistrarAsync(TipoEvento.CierreSesion, $"{User.Identity?.Name} cerró sesión.", usuarioId: usuarioId);
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Login");
    }
}
