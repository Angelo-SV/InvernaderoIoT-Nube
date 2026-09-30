namespace Invernadero.Web.Dominio;

/// <summary>
/// Bitácora del sistema (nota N4). Registra acciones automáticas con su regla y valor (RN-05)
/// y acciones manuales con su usuario (RN-10).
/// </summary>
public class EventoSistema
{
    public long Id { get; set; }

    public DateTime FechaUtc { get; set; }

    public int? ZonaId { get; set; }

    /// <summary>Null significa que la acción la hizo el Sistema.</summary>
    public int? UsuarioId { get; set; }

    public TipoEvento Tipo { get; set; }

    public TipoActuador? Actuador { get; set; }

    /// <summary>Por ejemplo "encender" o "apagar".</summary>
    public string? Accion { get; set; }

    /// <summary>Regla que originó la acción, por ejemplo "RN-07".</summary>
    public string? Regla { get; set; }

    public double? ValorObservado { get; set; }

    public string Descripcion { get; set; } = "";
}
