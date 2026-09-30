namespace Invernadero.Web.Dominio;

/// <summary>
/// Rangos ideales de un cultivo (RF-09, RN-02). Un mismo perfil puede usarse en varias zonas (RN-01).
/// </summary>
public class PerfilCultivo
{
    public int Id { get; set; }

    public string Nombre { get; set; } = "";

    public double TempMin { get; set; }
    public double TempMax { get; set; }

    public double HumAireMin { get; set; }
    public double HumAireMax { get; set; }

    public double HumSueloMin { get; set; }
    public double HumSueloMax { get; set; }

    public double LuzMin { get; set; }
    public double LuzMax { get; set; } = 20_000;

    /// <summary>Minutos que dura un riego automático (RF-12, RN-07).</summary>
    public int DuracionRiegoMin { get; set; } = 2;

    /// <summary>Minutos de espera entre riegos automáticos (RF-12, RN-07).</summary>
    public int EsperaRiegoMin { get; set; } = 15;

    public List<Zona> Zonas { get; set; } = [];
}
