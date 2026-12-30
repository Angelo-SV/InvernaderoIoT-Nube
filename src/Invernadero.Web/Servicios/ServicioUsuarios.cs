using System.ComponentModel.DataAnnotations;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>Datos de un usuario que llegan desde el formulario de Admin.</summary>
/// <param name="Contrasena">Obligatoria al crear; al editar, si viene vacía no se cambia.</param>
public record DatosUsuario(string Nombre, string Correo, Rol Rol, string? Contrasena);

/// <summary>
/// Reglas de negocio de los usuarios (M1):
/// - El correo es obligatorio y único, sin distinguir mayúsculas (HU-03.1).
/// - Las contraseñas tienen al menos 8 caracteres y se guardan con hash (RNF-09, HU-21).
/// - Los usuarios no se eliminan, se desactivan (RN-21).
/// - No se puede desactivar ni pasar a Operador al último Administrador activo (RN-22).
/// </summary>
public class ServicioUsuarios(
    InvernaderoDbContext db,
    IPasswordHasher<Usuario> hasher,
    ServicioEventos eventos,
    TimeProvider reloj,
    IOptions<OpcionesInvernadero> opciones)
{
    public const int LongitudMinimaContrasena = 8;
    public const string ErrorUltimoAdministrador = "No se puede: es el último Administrador activo (RN-22).";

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

    /// <summary>Crea un usuario activo (RF-03, HU-03).</summary>
    /// <param name="actorId">Administrador que hace el cambio (para la bitácora).</param>
    public async Task<ResultadoOperacion> CrearAsync(DatosUsuario datos, int? actorId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(datos.Contrasena))
        {
            return ResultadoOperacion.Falla("La contraseña inicial es obligatoria.", nameof(DatosUsuario.Contrasena));
        }

        var error = await ValidarDatosAsync(datos, idExistente: null, ct);
        if (error is not null)
        {
            return error;
        }

        var usuario = new Usuario
        {
            Nombre = datos.Nombre.Trim(),
            Correo = NormalizarCorreo(datos.Correo),
            Rol = datos.Rol,
            Activo = true,
            FechaCreacionUtc = reloj.GetUtcNow().UtcDateTime
        };
        usuario.HashContrasena = hasher.HashPassword(usuario, datos.Contrasena);

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se creó el usuario {usuario.Nombre} ({usuario.Correo}) con rol {usuario.Rol}.", usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Edita nombre, correo y rol; si viene una contraseña, la restablece (RF-03).</summary>
    public async Task<ResultadoOperacion> EditarAsync(int id, DatosUsuario datos, int? actorId, CancellationToken ct = default)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null)
        {
            return ResultadoOperacion.Falla("El usuario no existe.");
        }

        var error = await ValidarDatosAsync(datos, idExistente: id, ct);
        if (error is not null)
        {
            return error;
        }

        // RN-22: el último Administrador activo no puede pasar a Operador.
        if (usuario.Activo && usuario.Rol == Rol.Administrador && datos.Rol != Rol.Administrador
            && await EsUltimoAdministradorActivoAsync(id, ct))
        {
            return ResultadoOperacion.Falla(ErrorUltimoAdministrador, nameof(DatosUsuario.Rol));
        }

        usuario.Nombre = datos.Nombre.Trim();
        usuario.Correo = NormalizarCorreo(datos.Correo);
        usuario.Rol = datos.Rol;

        var restablecida = !string.IsNullOrWhiteSpace(datos.Contrasena);
        if (restablecida)
        {
            usuario.HashContrasena = hasher.HashPassword(usuario, datos.Contrasena!);
        }

        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se editó el usuario {usuario.Nombre} ({usuario.Correo}), rol {usuario.Rol}" +
            (restablecida ? ", con contraseña restablecida." : "."), usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Activa o desactiva un usuario; nunca lo elimina (RF-04, RN-21, RN-22).</summary>
    public async Task<ResultadoOperacion> CambiarEstadoAsync(int id, bool activo, int? actorId, CancellationToken ct = default)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null)
        {
            return ResultadoOperacion.Falla("El usuario no existe.");
        }

        if (usuario.Activo == activo)
        {
            return ResultadoOperacion.Ok(); // ya estaba así
        }

        if (!activo && usuario.Rol == Rol.Administrador && await EsUltimoAdministradorActivoAsync(id, ct))
        {
            return ResultadoOperacion.Falla(ErrorUltimoAdministrador);
        }

        usuario.Activo = activo;
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se {(activo ? "activó" : "desactivó")} el usuario {usuario.Nombre} ({usuario.Correo}).", usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>
    /// Cada usuario cambia su propia contraseña (RF-05, HU-21):
    /// debe escribir la actual y la nueva debe tener al menos 8 caracteres.
    /// </summary>
    public async Task<ResultadoOperacion> CambiarContrasenaAsync(
        int usuarioId, string actual, string nueva, CancellationToken ct = default)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId && u.Activo, ct);
        if (usuario is null)
        {
            return ResultadoOperacion.Falla("El usuario no existe o está inactivo.");
        }

        // La cuenta demo es pública (versión publicada, CLAUDE.md §11): si alguien cambiara su contraseña,
        // los demás visitantes quedarían fuera. El Administrador sí puede restablecerla.
        var correoDemo = opciones.Value.UsuarioDemo?.Correo;
        if (!string.IsNullOrWhiteSpace(correoDemo) && usuario.Correo == NormalizarCorreo(correoDemo))
        {
            return ResultadoOperacion.Falla("La contraseña de la cuenta demo no se puede cambiar.");
        }

        if (hasher.VerifyHashedPassword(usuario, usuario.HashContrasena, actual) == PasswordVerificationResult.Failed)
        {
            return ResultadoOperacion.Falla("La contraseña actual no es correcta.", "Actual");
        }

        if (string.IsNullOrEmpty(nueva) || nueva.Length < LongitudMinimaContrasena)
        {
            return ResultadoOperacion.Falla(
                $"La nueva contraseña debe tener al menos {LongitudMinimaContrasena} caracteres.", "Nueva");
        }

        usuario.HashContrasena = hasher.HashPassword(usuario, nueva);
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"{usuario.Nombre} cambió su contraseña.", usuarioId: usuario.Id, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Los correos se guardan sin espacios y en minúsculas, para que sean únicos sin distinguir mayúsculas.</summary>
    public static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();

    private async Task<ResultadoOperacion?> ValidarDatosAsync(DatosUsuario datos, int? idExistente, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre))
        {
            return ResultadoOperacion.Falla("El nombre es obligatorio.", nameof(DatosUsuario.Nombre));
        }

        if (string.IsNullOrWhiteSpace(datos.Correo) || !new EmailAddressAttribute().IsValid(datos.Correo.Trim()))
        {
            return ResultadoOperacion.Falla("Escriba un correo válido.", nameof(DatosUsuario.Correo));
        }

        if (!Enum.IsDefined(datos.Rol))
        {
            return ResultadoOperacion.Falla("El rol es obligatorio.", nameof(DatosUsuario.Rol));
        }

        if (!string.IsNullOrWhiteSpace(datos.Contrasena) && datos.Contrasena.Length < LongitudMinimaContrasena)
        {
            return ResultadoOperacion.Falla(
                $"La contraseña debe tener al menos {LongitudMinimaContrasena} caracteres.", nameof(DatosUsuario.Contrasena));
        }

        var correo = NormalizarCorreo(datos.Correo);
        var repetido = await db.Usuarios.AnyAsync(u => u.Correo == correo && u.Id != idExistente, ct);
        if (repetido)
        {
            return ResultadoOperacion.Falla("Ya existe un usuario con ese correo.", nameof(DatosUsuario.Correo));
        }

        return null;
    }

    /// <summary>True si no hay otro Administrador activo además del indicado.</summary>
    private async Task<bool> EsUltimoAdministradorActivoAsync(int id, CancellationToken ct) =>
        !await db.Usuarios.AnyAsync(u => u.Id != id && u.Activo && u.Rol == Rol.Administrador, ct);
}
