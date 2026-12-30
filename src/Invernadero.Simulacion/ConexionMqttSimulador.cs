using System.Text.Json;
using Invernadero.Compartido.Mqtt;
using MQTTnet;
using MQTTnet.Protocol;

namespace Invernadero.Simulacion;

/// <summary>
/// Conexión MQTT del simulador: reconexión cada pocos segundos, suscripción a los comandos
/// de cada dispositivo, respuesta con el estado y publicación de lecturas.
/// </summary>
public class ConexionMqttSimulador
{
    private readonly ConfiguracionSimulador _config;
    private readonly IReadOnlyDictionary<string, DispositivoSimulado> _dispositivos;
    private readonly Action<string> _info;
    private readonly Action<string> _advertencia;
    private readonly IMqttClient _cliente;

    public ConexionMqttSimulador(
        ConfiguracionSimulador config, IReadOnlyDictionary<string, DispositivoSimulado> dispositivos,
        Action<string> info, Action<string> advertencia)
    {
        _config = config;
        _dispositivos = dispositivos;
        _info = info;
        _advertencia = advertencia;
        _cliente = new MqttClientFactory().CreateMqttClient();
        _cliente.ApplicationMessageReceivedAsync += AlRecibirComando;
        _cliente.DisconnectedAsync += e =>
        {
            if (e.ClientWasConnected)
            {
                _advertencia($"Se perdió la conexión con el broker ({e.Reason}). Reintentando…");
            }
            return Task.CompletedTask;
        };
    }

    public bool Conectado => _cliente.IsConnected;

    /// <summary>Ciclo que mantiene la conexión: si no está conectado, conecta y se suscribe.</summary>
    public async Task MantenerConexionAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            if (!_cliente.IsConnected)
            {
                try
                {
                    await ConectarAsync(ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break; // se pidió detener la simulación
                }
                catch (Exception ex)
                {
                    // Incluye las esperas vencidas de MQTTnet, que también llegan como cancelación.
                    _advertencia($"No se pudo conectar a {_config.Mqtt.Host}:{_config.Mqtt.Puerto} ({ex.Message}). " +
                                 $"Se reintenta en {_config.SegundosReintento} s.");
                    await DesconectarAsync(); // si conectó pero falló la suscripción, se empieza de cero
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(_config.SegundosReintento), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        await DesconectarAsync();
    }

    private async Task DesconectarAsync()
    {
        if (!_cliente.IsConnected)
        {
            return;
        }

        try
        {
            await _cliente.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), CancellationToken.None);
        }
        catch (Exception ex)
        {
            _advertencia($"No se pudo cerrar la conexión con el broker: {ex.Message}");
        }
    }

    private async Task ConectarAsync(CancellationToken ct)
    {
        var clientId = $"invernadero-sim-{Guid.NewGuid().ToString("N")[..8]}";
        var opciones = new MqttClientOptionsBuilder()
            .WithTcpServer(_config.Mqtt.Host, _config.Mqtt.Puerto)
            .WithClientId(clientId)
            .WithCleanSession(true)
            .Build();

        await _cliente.ConnectAsync(opciones, ct);

        // Cada dispositivo escucha solo sus propios comandos.
        var suscripcion = new MqttClientSubscribeOptionsBuilder();
        foreach (var id in _dispositivos.Keys)
        {
            suscripcion.WithTopicFilter(Topics.Comandos(_config.Mqtt.PrefijoTopics, id), MqttQualityOfServiceLevel.AtLeastOnce);
        }
        await _cliente.SubscribeAsync(suscripcion.Build(), ct);

        _info($"Conectado a {_config.Mqtt.Host}:{_config.Mqtt.Puerto} como {clientId}.");

        // Al conectarse, cada dispositivo informa el estado de sus actuadores.
        foreach (var dispositivo in _dispositivos.Values)
        {
            await PublicarEstadoAsync(dispositivo, null, ct);
        }
    }

    public async Task PublicarLecturaAsync(DispositivoSimulado dispositivo, LecturaMensaje lectura, CancellationToken ct)
    {
        await PublicarAsync(
            Topics.Lecturas(_config.Mqtt.PrefijoTopics, dispositivo.Id),
            JsonSerializer.Serialize(lectura, OpcionesJson.Mensajes),
            MqttQualityOfServiceLevel.AtMostOnce, ct);
    }

    public async Task PublicarEstadoAsync(DispositivoSimulado dispositivo, string? comandoId, CancellationToken ct)
    {
        if (dispositivo.Desconectado)
        {
            return;
        }

        await PublicarAsync(
            Topics.Estado(_config.Mqtt.PrefijoTopics, dispositivo.Id),
            JsonSerializer.Serialize(dispositivo.Estado(comandoId), OpcionesJson.Mensajes),
            MqttQualityOfServiceLevel.AtLeastOnce, ct);
    }

    private async Task PublicarAsync(string topic, string json, MqttQualityOfServiceLevel qos, CancellationToken ct)
    {
        if (!_cliente.IsConnected)
        {
            return;
        }

        var mensaje = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(json)
            .WithQualityOfServiceLevel(qos)
            .Build();

        try
        {
            await _cliente.PublishAsync(mensaje, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _advertencia($"No se pudo publicar en {topic}: {ex.Message}");
        }
    }

    private Task AlRecibirComando(MqttApplicationMessageReceivedEventArgs e)
    {
        var topic = e.ApplicationMessage.Topic;
        if (!Topics.IntentarLeer(topic, _config.Mqtt.PrefijoTopics, out var id, out var tipo)
            || tipo != TipoTopic.Comandos
            || !_dispositivos.TryGetValue(id, out var dispositivo))
        {
            return Task.CompletedTask;
        }

        ComandoMensaje? comando = null;
        try
        {
            comando = JsonSerializer.Deserialize<ComandoMensaje>(e.ApplicationMessage.ConvertPayloadToString(), OpcionesJson.Mensajes);
        }
        catch (JsonException)
        {
            // se informa abajo
        }

        if (comando is null)
        {
            _advertencia($"{id}: comando con formato inválido, se ignora.");
            return Task.CompletedTask;
        }

        if (dispositivo.Desconectado || dispositivo.IgnoraComandos)
        {
            _advertencia($"{id}: comando {comando.Accion} {comando.Actuador} IGNORADO (escenario {dispositivo.DescribirEscenario()}).");
            return Task.CompletedTask;
        }

        // Se responde en otra tarea para no bloquear la recepción de mensajes.
        _ = ResponderComandoAsync(dispositivo, comando);
        return Task.CompletedTask;
    }

    private async Task ResponderComandoAsync(DispositivoSimulado dispositivo, ComandoMensaje comando)
    {
        // Retraso aleatorio para parecerse a un dispositivo real.
        await Task.Delay(Random.Shared.Next(300, 801));

        if (!dispositivo.AplicarComando(comando))
        {
            _advertencia($"{dispositivo.Id}: comando desconocido ({comando.Accion} {comando.Actuador}), se ignora.");
            return;
        }

        _info($"{dispositivo.Id}: comando recibido → {comando.Accion} {comando.Actuador}.");
        await PublicarEstadoAsync(dispositivo, comando.ComandoId, CancellationToken.None);
    }
}
