namespace Invernadero.Web.Configuracion;

/// <summary>
/// Sección "Invernadero" de appsettings.json: datos generales de la instalación.
/// </summary>
public class OpcionesInvernadero
{
    public const string Seccion = "Invernadero";

    /// <summary>Zona horaria IANA en la que se muestran las fechas (RNF-19).</summary>
    public string ZonaHoraria { get; set; } = "America/Costa_Rica";

    /// <summary>Respaldo con el nombre de Windows, por si el sistema no reconoce el nombre IANA (RNF-19).</summary>
    public string ZonaHorariaWindows { get; set; } = "Central America Standard Time";

    /// <summary>Minutos de inactividad tras los cuales la sesión expira (se renueva con cada uso).</summary>
    public int MinutosSesion { get; set; } = 30;
}
