using System.Text.Json;
using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Configuracion;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Protocol;

namespace Invernadero.Web.Mqtt;

/// <summary>
/// Publica comandos hacia los dispositivos. Es una interfaz para poder reemplazarla en las pruebas.
/// </summary>
public interface IPublicadorComandos
{
    /// <summary>Devuelve false si no hay conexión con el broker o si la publicación falla.</summary>
    Task<bool> PublicarComandoAsync(string dispositivoId, ComandoMensaje comando, CancellationToken ct = default);
}

/// <summary>
/// Publica comandos hacia los dispositivos usando el mismo cliente MQTT que la ingesta (RF-29).
/// La usa ServicioComandos.
/// </summary>
public class ServicioPublicacionMqtt(
    IMqttClient cliente,
    IOptions<OpcionesMqtt> opciones,
    ILogger<ServicioPublicacionMqtt> logger) : IPublicadorComandos
{
    /// <summary>
    /// Publica un comando en <c>{prefijo}/{dispositivoId}/comandos</c> con QoS 1.
    /// Devuelve false si no hay conexión con el broker o si la publicación falla.
    /// </summary>
    public async Task<bool> PublicarComandoAsync(string dispositivoId, ComandoMensaje comando, CancellationToken ct = default)
    {
        if (!cliente.IsConnected)
        {
            logger.LogWarning("No se envió el comando {ComandoId} a {Dispositivo}: no hay conexión con el broker MQTT.",
                comando.ComandoId, dispositivoId);
            return false;
        }

        var mensaje = new MqttApplicationMessageBuilder()
            .WithTopic(Topics.Comandos(opciones.Value.PrefijoTopics, dispositivoId))
            .WithPayload(JsonSerializer.Serialize(comando, OpcionesJson.Mensajes))
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        try
        {
            await cliente.PublishAsync(mensaje, ct);
            logger.LogInformation("Comando enviado a {Dispositivo}: {Accion} {Actuador} ({ComandoId}).",
                dispositivoId, comando.Accion, comando.Actuador, comando.ComandoId);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("No se pudo publicar el comando {ComandoId} a {Dispositivo}: {Error}",
                comando.ComandoId, dispositivoId, ex.Message);
            return false;
        }
    }
}
