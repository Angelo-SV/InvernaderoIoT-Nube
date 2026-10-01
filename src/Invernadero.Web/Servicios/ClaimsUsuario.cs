using System.Security.Claims;
using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Datos del usuario que viajan en la cookie de sesión (claims): Id, nombre, correo y rol (spec §6).
/// </summary>
public static class ClaimsUsuario
{
    public static ClaimsPrincipal Crear(Usuario usuario)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Nombre),
            new(ClaimTypes.Email, usuario.Correo),
            new(ClaimTypes.Role, usuario.Rol.ToString())
        };
        var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identidad);
    }

    /// <summary>Id del usuario que inició sesión, o null si no hay sesión.</summary>
    public static int? ObtenerUsuarioId(this ClaimsPrincipal principal)
    {
        return int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    }

    /// <summary>Nombre del rol para mostrar en la interfaz.</summary>
    public static string ObtenerRol(this ClaimsPrincipal principal) => principal.FindFirstValue(ClaimTypes.Role) ?? "";
}
