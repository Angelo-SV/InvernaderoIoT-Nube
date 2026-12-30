using Invernadero.Simulacion;
using Invernadero.Web.Configuracion;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Modo demo (CLAUDE.md §11): simula los dispositivos dentro del mismo servidor.
/// Publica por el broker MQTT con su propia conexión, como un dispositivo real: la web recibe esas
/// lecturas por el mismo camino de siempre y no sabe que son simuladas.
/// Solo se registra si Demo:Activo = true (ver Program.cs).
/// </summary>
public class SimuladorDemoService(
    IOptions<OpcionesDemo> demo,
    IOptions<OpcionesMqtt> mqtt,
    IOptions<OpcionesInvernadero> invernadero,
    TimeProvider reloj,
    ILogger<SimuladorDemoService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = CrearConfiguracion(demo.Value, mqtt.Value, invernadero.Value);
        if (config.Dispositivos.Count == 0)
        {
            logger.LogWarning("El modo demo está activo, pero Demo:Dispositivos está vacío: no se simula nada.");
            return;
        }

        logger.LogInformation("Modo demo activo: la web simula {Dispositivos}.",
            string.Join(", ", config.Dispositivos.Select(d => d.DispositivoId)));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var motor = new MotorSimulacion(config, reloj,
                    mensaje => logger.LogInformation("Demo: {Mensaje}", mensaje),
                    mensaje => logger.LogWarning("Demo: {Mensaje}", mensaje));
                await motor.EjecutarAsync(alMedir: null, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Un error de la simulación no debe tumbar la aplicación: se vuelve a empezar.
                logger.LogError(ex, "La simulación del modo demo falló. Se reinicia en {Segundos} s.", config.SegundosReintento);
                await Task.Delay(TimeSpan.FromSeconds(config.SegundosReintento), reloj, stoppingToken);
            }
        }
    }

    /// <summary>El simulador usa el mismo broker, prefijo y zona horaria que la web.</summary>
    public static ConfiguracionSimulador CrearConfiguracion(OpcionesDemo demo, OpcionesMqtt mqtt, OpcionesInvernadero invernadero) => new()
    {
        Mqtt = new ConfiguracionMqtt { Host = mqtt.Host, Puerto = mqtt.Puerto, PrefijoTopics = mqtt.PrefijoTopics },
        SegundosReintento = mqtt.SegundosReintento,
        IntervaloSegundos = demo.IntervaloSegundos,
        ZonaHoraria = invernadero.ZonaHoraria,
        ZonaHorariaWindows = invernadero.ZonaHorariaWindows,
        Dispositivos = demo.Dispositivos
    };
}
