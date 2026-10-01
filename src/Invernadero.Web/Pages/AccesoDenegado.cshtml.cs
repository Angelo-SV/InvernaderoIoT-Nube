using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages;

/// <summary>
/// Se muestra cuando un usuario intenta abrir una página para la que no tiene permiso (RNF-11).
/// Responde con el código HTTP 403 (Prohibido).
/// </summary>
[AllowAnonymous]
public class AccesoDenegadoModel : PageModel
{
    public void OnGet()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
    }
}
