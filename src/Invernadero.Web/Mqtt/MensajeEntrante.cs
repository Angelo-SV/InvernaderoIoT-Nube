namespace Invernadero.Web.Mqtt;

/// <summary>
/// Mensaje MQTT recibido y aún sin procesar. Viaja por la cola interna (Channel)
/// entre IngestaMqttService y ProcesadorMensajesService (RNF-07).
/// </summary>
/// <param name="Topic">Topic en el que llegó.</param>
/// <param name="Payload">Contenido (JSON) como texto.</param>
/// <param name="RecibidoUtc">Hora de recepción en el servidor; es la fecha que se guarda en la lectura.</param>
public record MensajeEntrante(string Topic, string Payload, DateTime RecibidoUtc);
