namespace Invernadero.Web.Dominio;

/// <summary>Alerta generada por el sistema (M7). Se usa a partir de la Fase 5.</summary>
public class Alerta
{
    public int Id { get; set; }

    public int ZonaId { get; set; }

    public TipoAlerta Tipo { get; set; }

    /// <summary>Variable fuera de rango (solo en alertas FueraDeRango).</summary>
    public Variable? Variable { get; set; }

    /// <summary>Actuador involucrado (solo en alertas ComandoNoConfirmado).</summary>
    public TipoActuador? Actuador { get; set; }

    public double? ValorObservado { get; set; }

    public double? Umbral { get; set; }

    public Severidad Severidad { get; set; }

    public EstadoAlerta Estado { get; set; } = EstadoAlerta.Activa;

    public string Mensaje { get; set; } = "";

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime? FechaAtencionUtc { get; set; }

    public int? AtendidaPorUsuarioId { get; set; }

    public string? Comentario { get; set; }
}
