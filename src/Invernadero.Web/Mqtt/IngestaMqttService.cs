using System.Threading.Channels;
using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Configuracion;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Protocol;

namespace Invernadero.Web.Mqtt;

/// <summary>
/// Mantiene la conexión con el broker MQTT y recibe los mensajes de todos los dispositivos
/// (RF-13, RF-19, RNF-14).
///
/// MQTTnet 5 no trae reconexión automática, así que se hace a mano: cada
/// <c>SegundosReintento</c> se revisa si el cliente está conectado; si no, se conecta
/// y se vuelve a suscribir.
///
/// Al recibir un mensaje solo lo pone en la cola interna y retorna de inmediato;
/// el procesamiento lo hace ProcesadorMensajesService (RNF-07).
/// </summary>
public class IngestaMqttService(
    IMqttClient cliente,
    Channel<MensajeEntrante> cola,
    IOptions<OpcionesMqtt> opciones,
    TimeProvider reloj,
    ILogger<IngestaMqttService> logger) : BackgroundService
{
    private readonly OpcionesMqtt _opciones = opciones.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        cliente.ApplicationMessageReceivedAsync += AlRecibirMensaje;
        cliente.DisconnectedAsync += AlDesconectarse;

        var espera = TimeSpan.FromSeconds(_opciones.SegundosReintento);

        while (!stoppingToken.IsCancellationRequested)
        {
            if (!cliente.IsConnected)
            {
                try
                {
                    await ConectarYSuscribirAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning("No se pudo conectar al broker MQTT {Host}:{Puerto} ({Error}). Se reintenta en {Segundos} s.",
                        _opciones.Host, _opciones.Puerto, ex.Message, _opciones.SegundosReintento);
                }
            }

            try
            {
                await Task.Delay(espera, reloj, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ConectarYSuscribirAsync(CancellationToken ct)
    {
        // El broker público desconecta clientes con el mismo Id, por eso se agrega un sufijo aleatorio.
        var clientId = $"{_opciones.ClientIdBase}-{Guid.NewGuid().ToString("N")[..8]}";

        var opcionesConexion = new MqttClientOptionsBuilder()
            .WithTcpServer(_opciones.Host, _opciones.Puerto)
            .WithClientId(clientId)
            .WithCleanSession(true)
            .Build();

        await cliente.ConnectAsync(opcionesConexion, ct);

        var opcionesSuscripcion = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(Topics.SuscripcionLecturas(_opciones.PrefijoTopics), MqttQualityOfServiceLevel.AtMostOnce)
            .WithTopicFilter(Topics.SuscripcionEstado(_opciones.PrefijoTopics), MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        await cliente.SubscribeAsync(opcionesSuscripcion, ct);

        logger.LogInformation("Conectado al broker MQTT {Host}:{Puerto} como {ClientId}. Suscrito a {Prefijo}/+/lecturas y {Prefijo}/+/estado.",
            _opciones.Host, _opciones.Puerto, clientId, _opciones.PrefijoTopics, _opciones.PrefijoTopics);
    }

    private Task AlRecibirMensaje(MqttApplicationMessageReceivedEventArgs e)
    {
        var mensaje = new MensajeEntrante(
            e.ApplicationMessage.Topic,
            e.ApplicationMessage.ConvertPayloadToString(),
            reloj.GetUtcNow().UtcDateTime);

        // La cola descarta el mensaje más viejo si se llena, así que nunca bloquea.
        cola.Writer.TryWrite(mensaje);
        return Task.CompletedTask;
    }

    private Task AlDesconectarse(MqttClientDisconnectedEventArgs e)
    {
        if (e.ClientWasConnected)
        {
            logger.LogWarning("Se perdió la conexión con el broker MQTT ({Motivo}). Se reintenta en {Segundos} s.",
                e.Reason, _opciones.SegundosReintento);
        }
        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (cliente.IsConnected)
        {
            await cliente.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), cancellationToken);
        }
        await base.StopAsync(cancellationToken);
    }
}
