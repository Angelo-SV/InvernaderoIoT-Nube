using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Reglas de negocio de los usuarios (M1).
/// Las contraseñas siempre se guardan con hash (RNF-09).
/// </summary>
public class ServicioUsuarios(InvernaderoDbContext db, IPasswordHasher<Usuario> hasher)
{
    /// <summary>
    /// Devuelve el usuario si el correo y la contraseña son correctos y está activo (RF-01, HU-01, RN-21).
    /// Si algo falla devuelve null, sin decir qué dato falló (HU-01.2).
    /// </summary>
    public async Task<Usuario?> ValidarCredencialesAsync(string correo, string contrasena, CancellationToken ct = default)
    {
        var correoNormalizado = NormalizarCorreo(correo);
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Correo == correoNormalizado, ct);

        if (usuario is null || !usuario.Activo)
        {
            return null;
        }

        var resultado = hasher.VerifyHashedPassword(usuario, usuario.HashContrasena, contrasena);
        return resultado == PasswordVerificationResult.Failed ? null : usuario;
    }

    /// <summary>Los correos se guardan sin espacios y en minúsculas, para que sean únicos sin distinguir mayúsculas.</summary>
    public static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();
}
