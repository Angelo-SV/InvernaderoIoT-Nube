using System.Text.Json;
using System.Text.Json.Serialization;

namespace Invernadero.Compartido.Mqtt;

/// <summary>
/// Opciones de System.Text.Json para todos los mensajes MQTT (web y simulador).
/// </summary>
public static class OpcionesJson
{
    public static readonly JsonSerializerOptions Mensajes = new()
    {
        // Propiedades en camelCase: "dispositivoId", "humedadSuelo", ...
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // Los números deben venir como números: "26.4" (texto) se rechaza.
        NumberHandling = JsonNumberHandling.Strict,

        // Un null en un campo que no admite null (p. ej. "temperatura": null) se rechaza.
        RespectNullableAnnotations = true
    };
}
