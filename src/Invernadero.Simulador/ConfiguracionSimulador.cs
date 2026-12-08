using System.Text.Json;

namespace Invernadero.Simulador;

/// <summary>
/// Configuración del simulador, leída de su appsettings.json (ESPECIFICACION_TECNICA.md §8).
/// Se lee con System.Text.Json para no agregar paquetes.
/// </summary>
public class ConfiguracionSimulador
{
    public ConfiguracionMqtt Mqtt { get; set; } = new();

    /// <summary>Cada cuántos segundos publica cada dispositivo una lectura.</summary>
    public int IntervaloSegundos { get; set; } = 5;

    /// <summary>Cada cuántos segundos publica cada dispositivo su estado aunque no haya comandos.</summary>
    public int SegundosEstadoPeriodico { get; set; } = 30;

    /// <summary>Segundos entre intentos de reconexión al broker.</summary>
    public int SegundosReintento { get; set; } = 5;

    /// <summary>Zona horaria para el ciclo de día y noche (nombre IANA y respaldo de Windows).</summary>
    public string ZonaHoraria { get; set; } = "America/Costa_Rica";
    public string ZonaHorariaWindows { get; set; } = "Central America Standard Time";

    public List<ConfiguracionDispositivo> Dispositivos { get; set; } = [];

    public static ConfiguracionSimulador Cargar(string ruta)
    {
        var json = File.ReadAllText(ruta);
        var opciones = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        return JsonSerializer.Deserialize<ConfiguracionSimulador>(json, opciones)
               ?? throw new InvalidOperationException($"El archivo {ruta} está vacío.");
    }

    public TimeZoneInfo ObtenerZonaHoraria()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ZonaHoraria);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(ZonaHorariaWindows);
        }
    }
}

public class ConfiguracionMqtt
{
    public string Host { get; set; } = "broker.hivemq.com";
    public int Puerto { get; set; } = 1883;
    public string PrefijoTopics { get; set; } = "fidelitas-sc935-invernadero-nube";
}

public class ConfiguracionDispositivo
{
    public string DispositivoId { get; set; } = "";

    /// <summary>Temperatura media del día (°C).</summary>
    public double TempBase { get; set; }

    /// <summary>Humedad del aire media (%).</summary>
    public double HumAireBase { get; set; }

    /// <summary>Humedad del suelo al arrancar (%).</summary>
    public double HumSueloInicial { get; set; }

    /// <summary>Luz máxima al mediodía (lx).</summary>
    public double LuzPico { get; set; }
}
