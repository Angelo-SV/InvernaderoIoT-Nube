namespace Invernadero.Web.Servicios;

/// <summary>
/// Resultado de una operación de negocio: éxito, o el motivo del error en español para mostrarlo al usuario.
/// </summary>
/// <param name="Campo">Campo del formulario al que corresponde el error (null si es general).</param>
public record ResultadoOperacion(bool Exito, string? Error = null, string? Campo = null)
{
    public static ResultadoOperacion Ok() => new(true);

    public static ResultadoOperacion Falla(string error, string? campo = null) => new(false, error, campo);
}
