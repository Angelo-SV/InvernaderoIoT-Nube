using System.Text.Json;
using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>Resultado de validar un mensaje MQTT: el mensaje ya interpretado y su zona, o el motivo del rechazo.</summary>
public record ResultadoValidacion<T>(bool EsValida, T? Mensaje, int ZonaId, string? Motivo) where T : class
{
    public static ResultadoValidacion<T> Valida(T mensaje, int zonaId) => new(true, mensaje, zonaId, null);

    public static ResultadoValidacion<T> Rechazada(string motivo) => new(false, null, 0, motivo);
}

/// <summary>
/// Valida los mensajes que llegan por MQTT antes de guardarlos (RF-14, RF-16, RN-23, RNF-15).
/// Es una clase pura: no usa base de datos, MQTT ni reloj, así que se prueba fácilmente.
/// Una lectura se descarta si:
///   1. el JSON es inválido o le falta un campo;
///   2. el dispositivoId del JSON no coincide con el del topic;
///   3. no existe una zona activa con ese dispositivo;
///   4. algún valor está fuera del rango físico (límites inclusivos).
/// </summary>
public static class ValidadorLecturas
{
    /// <param name="dispositivoIdTopic">Dispositivo tomado del topic.</param>
    /// <param name="json">Contenido del mensaje.</param>
    /// <param name="buscarZonaActiva">Devuelve el Id de la zona activa de un dispositivo, o null si no existe o está inactiva.</param>
    public static ResultadoValidacion<LecturaMensaje> ValidarLectura(
        string dispositivoIdTopic, string json, Func<string, int?> buscarZonaActiva)
    {
        var comun = ValidarComun<LecturaMensaje>(dispositivoIdTopic, json, buscarZonaActiva, l => l.DispositivoId);
        if (!comun.EsValida)
        {
            return comun;
        }

        var lectura = comun.Mensaje!;
        var motivoRango =
            FueraDeRango("temperatura", lectura.Temperatura, RangosFisicos.TemperaturaMin, RangosFisicos.TemperaturaMax)
            ?? FueraDeRango("humedadAire", lectura.HumedadAire, RangosFisicos.HumedadMin, RangosFisicos.HumedadMax)
            ?? FueraDeRango("humedadSuelo", lectura.HumedadSuelo, RangosFisicos.HumedadMin, RangosFisicos.HumedadMax)
            ?? FueraDeRango("luz", lectura.Luz, RangosFisicos.LuzMin, RangosFisicos.LuzMax);

        return motivoRango is null ? comun : ResultadoValidacion<LecturaMensaje>.Rechazada(motivoRango);
    }

    /// <summary>Valida un mensaje de estado de actuadores (RF-17): JSON, dispositivo y zona.</summary>
    public static ResultadoValidacion<EstadoMensaje> ValidarEstado(
        string dispositivoIdTopic, string json, Func<string, int?> buscarZonaActiva)
    {
        return ValidarComun<EstadoMensaje>(dispositivoIdTopic, json, buscarZonaActiva, e => e.DispositivoId);
    }

    private static ResultadoValidacion<T> ValidarComun<T>(
        string dispositivoIdTopic, string json, Func<string, int?> buscarZonaActiva, Func<T, string> obtenerDispositivo)
        where T : class
    {
        // 1. Formato: JSON válido y con todos los campos obligatorios.
        T? mensaje;
        try
        {
            mensaje = JsonSerializer.Deserialize<T>(json, OpcionesJson.Mensajes);
        }
        catch (JsonException ex)
        {
            return ResultadoValidacion<T>.Rechazada($"JSON inválido o incompleto: {ex.Message}");
        }

        if (mensaje is null)
        {
            return ResultadoValidacion<T>.Rechazada("El mensaje está vacío.");
        }

        // 2. El dispositivo del JSON debe ser el mismo del topic (RF-16).
        var dispositivoJson = obtenerDispositivo(mensaje);
        if (dispositivoJson != dispositivoIdTopic)
        {
            return ResultadoValidacion<T>.Rechazada(
                $"El dispositivo del mensaje ('{dispositivoJson}') no coincide con el del topic ('{dispositivoIdTopic}').");
        }

        // 3. Debe existir una zona activa asociada a ese dispositivo (RF-08).
        var zonaId = buscarZonaActiva(dispositivoIdTopic);
        if (zonaId is null)
        {
            return ResultadoValidacion<T>.Rechazada(
                $"No hay una zona activa con el dispositivo '{dispositivoIdTopic}'.");
        }

        return ResultadoValidacion<T>.Valida(mensaje, zonaId.Value);
    }

    private static string? FueraDeRango(string campo, double valor, double minimo, double maximo)
    {
        return valor < minimo || valor > maximo
            ? $"El valor de {campo} ({valor}) está fuera del rango físico ({minimo} a {maximo})."
            : null;
    }
}
