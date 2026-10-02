namespace Invernadero.Web.Dominio;

/// <summary>Riego diario a una hora fija (HU-22, nota N7). Lo ejecuta SupervisorService.</summary>
public class RiegoProgramado
{
    public int Id { get; set; }

    public int ZonaId { get; set; }

    /// <summary>Hora del día, en hora de Costa Rica.</summary>
    public TimeOnly HoraLocal { get; set; }

    public int DuracionMin { get; set; }

    public bool Activo { get; set; } = true;

    /// <summary>Último día (hora de Costa Rica) en que se ejecutó, para no repetirlo el mismo día.</summary>
    public DateOnly? UltimaEjecucionFechaLocal { get; set; }
}
