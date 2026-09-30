namespace Invernadero.Web.Dominio;

/// <summary>
/// Zona de cultivo del invernadero (RF-06). Cada zona tiene un único perfil (RN-01)
/// y un dispositivo que envía sus lecturas (RF-16). Agregar una zona es agregar un registro,
/// no escribir código (RNF-17).
/// </summary>
public class Zona
{
    public int Id { get; set; }

    public string Nombre { get; set; } = "";

    public string? Descripcion { get; set; }

    /// <summary>Identificador del dispositivo, igual al que aparece en los topics MQTT. Único.</summary>
    public string DispositivoId { get; set; } = "";

    public int PerfilCultivoId { get; set; }
    public PerfilCultivo? PerfilCultivo { get; set; }

    public ModoZona Modo { get; set; } = ModoZona.Automatico;

    /// <summary>Una zona inactiva no se muestra ni se evalúa (RF-08).</summary>
    public bool Activa { get; set; } = true;

    /// <summary>Caudal del riego, para estimar el consumo de agua (RF-45, nota N6).</summary>
    public double CaudalLitrosPorMinuto { get; set; } = 2.0;

    public List<Actuador> Actuadores { get; set; } = [];
}
