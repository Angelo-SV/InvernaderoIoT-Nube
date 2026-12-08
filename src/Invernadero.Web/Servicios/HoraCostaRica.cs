using Invernadero.Web.Configuracion;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Convierte fechas UTC a hora de Costa Rica para mostrarlas (RNF-19).
/// Usa el nombre IANA ("America/Costa_Rica") y, si el sistema no lo reconoce,
/// el nombre de Windows ("Central America Standard Time").
/// </summary>
public class HoraCostaRica
{
    private readonly TimeZoneInfo _zona;

    public HoraCostaRica(IOptions<OpcionesInvernadero> opciones)
    {
        _zona = BuscarZona(opciones.Value.ZonaHoraria, opciones.Value.ZonaHorariaWindows);
    }

    /// <summary>Nombre de la zona encontrada; se escribe en el log al arrancar (en Azure Linux: "America/Costa_Rica").</summary>
    public string IdZona => _zona.Id;

    public DateTime DesdeUtc(DateTime fechaUtc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc), _zona);

    /// <summary>Formato corto para la interfaz, por ejemplo "29/09/2026 14:05:10".</summary>
    public string Formatear(DateTime fechaUtc) => DesdeUtc(fechaUtc).ToString("dd/MM/yyyy HH:mm:ss");

    /// <summary>
    /// Inicio de un día de Costa Rica (00:00 hora local) expresado en UTC.
    /// Sirve para filtrar por fechas que el usuario escribe en hora local (RNF-19).
    /// </summary>
    public DateTime InicioDelDiaEnUtc(DateOnly dia) =>
        TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), _zona);

    /// <summary>Solo la hora, por ejemplo "14:05:10".</summary>
    public string FormatearHora(DateTime fechaUtc) => DesdeUtc(fechaUtc).ToString("HH:mm:ss");

    private static TimeZoneInfo BuscarZona(string nombreIana, string nombreWindows)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(nombreIana);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(nombreWindows);
        }
    }
}
