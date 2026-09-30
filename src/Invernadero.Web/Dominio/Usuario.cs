namespace Invernadero.Web.Dominio;

/// <summary>Persona que usa el sistema (M1). Los usuarios no se eliminan, se desactivan (RN-21).</summary>
public class Usuario
{
    public int Id { get; set; }

    public string Nombre { get; set; } = "";

    /// <summary>Se guarda en minúsculas; es único.</summary>
    public string Correo { get; set; } = "";

    /// <summary>Hash generado por PasswordHasher (RNF-09). Nunca la contraseña en texto plano.</summary>
    public string HashContrasena { get; set; } = "";

    public Rol Rol { get; set; }

    public bool Activo { get; set; } = true;

    public DateTime FechaCreacionUtc { get; set; }
}
