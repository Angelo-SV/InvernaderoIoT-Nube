namespace Invernadero.Web.Dominio;

/// <summary>
/// Intervalo en que el riego de una zona estuvo encendido.
/// Sirve para calcular minutos de riego y agua usada (RF-44, RF-45).
/// </summary>
public class PeriodoRiego
{
    public int Id { get; set; }

    public int ZonaId { get; set; }

    public DateTime InicioUtc { get; set; }

    /// <summary>Null mientras el riego sigue encendido.</summary>
    public DateTime? FinUtc { get; set; }

    public OrigenAccion Origen { get; set; }
}
