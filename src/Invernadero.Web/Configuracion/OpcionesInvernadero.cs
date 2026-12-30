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

    /// <summary>
    /// Modo WAL de SQLite. Se apaga en Azure, donde la BD vive en /home (un disco de red en el que
    /// WAL no funciona bien); ahí se usa el modo normal de SQLite (DELETE).
    /// </summary>
    public bool UsarWal { get; set; } = true;

    /// <summary>Días que se conservan las lecturas; las más viejas se borran cada hora. 0 = conservarlas todas.</summary>
    public int DiasRetencionLecturas { get; set; }

    /// <summary>
    /// Solo Production (CLAUDE.md §11): contraseña inicial del Administrador. Viene de la variable de
    /// entorno Invernadero__ContrasenaAdminInicial y nunca se escribe en el repo. Se usa solo la primera
    /// vez (BD vacía); después se cambia desde la aplicación.
    /// </summary>
    public string? ContrasenaAdminInicial { get; set; }

    /// <summary>Solo Production: usuario demo con rol Operador, publicado en el README.</summary>
    public OpcionesUsuarioDemo? UsuarioDemo { get; set; }
}

/// <summary>Datos del usuario demo (sección Invernadero:UsuarioDemo de appsettings.Production.json).</summary>
public class OpcionesUsuarioDemo
{
    public string Nombre { get; set; } = "Usuario demo";
    public string Correo { get; set; } = "";
    public string Contrasena { get; set; } = "";
}
