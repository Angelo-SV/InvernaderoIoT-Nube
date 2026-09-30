namespace Invernadero.Web.Dominio;

/// <summary>
/// Medición recibida de un dispositivo: una fila por mensaje con las 4 variables,
/// la fecha y el dispositivo de origen (RF-15, RF-16, RN-04).
/// </summary>
public class Lectura
{
    public long Id { get; set; }

    public int ZonaId { get; set; }

    public string DispositivoId { get; set; } = "";

    /// <summary>Hora de recepción en el servidor, en UTC.</summary>
    public DateTime FechaUtc { get; set; }

    public double Temperatura { get; set; }
    public double HumedadAire { get; set; }
    public double HumedadSuelo { get; set; }
    public double Luz { get; set; }
}
