using System.Security.Claims;
using Invernadero.Web.Datos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Revisa en cada solicitud que el usuario de la cookie siga activo y con el mismo rol.
/// Si el Administrador lo desactivó (RN-21) o le cambió el rol (RF-03), la sesión se cierra
/// de inmediato en lugar de esperar a que la cookie expire.
/// </summary>
public static class ValidacionSesion
{
    public static async Task ValidarAsync(CookieValidatePrincipalContext contexto)
    {
        var principal = contexto.Principal;
        var usuarioId = principal?.ObtenerUsuarioId();
        var rolEnCookie = principal?.FindFirstValue(ClaimTypes.Role);

        var vigente = false;
        if (usuarioId is not null)
        {
            var db = contexto.HttpContext.RequestServices.GetRequiredService<InvernaderoDbContext>();
            var usuario = await db.Usuarios
                .AsNoTracking()
                .Where(u => u.Id == usuarioId)
                .Select(u => new { u.Activo, u.Rol })
                .SingleOrDefaultAsync();

            vigente = usuario is not null && usuario.Activo && usuario.Rol.ToString() == rolEnCookie;
        }

        if (!vigente)
        {
            contexto.RejectPrincipal();
            await contexto.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
