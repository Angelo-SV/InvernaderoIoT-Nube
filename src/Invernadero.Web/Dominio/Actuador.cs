namespace Invernadero.Web.Dominio;

/// <summary>
/// Actuador de una zona. Guarda el último estado confirmado por el dispositivo (RF-17).
/// </summary>
public class Actuador
{
    public int Id { get; set; }

    public int ZonaId { get; set; }

    public TipoActuador Tipo { get; set; }

    public bool Encendido { get; set; }

    public DateTime UltimoCambioUtc { get; set; }
}
