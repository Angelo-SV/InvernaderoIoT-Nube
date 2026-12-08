namespace Invernadero.Web.Configuracion;

/// <summary>
/// Sección "Mqtt" de appsettings.json: conexión al broker (RF-13, RF-19, RNF-14).
/// </summary>
public class OpcionesMqtt
{
    public const string Seccion = "Mqtt";

    public string Host { get; set; } = "broker.hivemq.com";

    public int Puerto { get; set; } = 1883;

    /// <summary>Prefijo de todos los topics. Debe ser único porque el broker es público.</summary>
    public string PrefijoTopics { get; set; } = "fidelitas-sc935-invernadero-nube";

    /// <summary>Base del ClientId; se le agregan 8 caracteres aleatorios al conectar.</summary>
    public string ClientIdBase { get; set; } = "invernadero-web";

    /// <summary>Segundos entre intentos de reconexión al broker (RNF-14).</summary>
    public int SegundosReintento { get; set; } = 5;
}
