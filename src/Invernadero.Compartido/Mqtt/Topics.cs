namespace Invernadero.Compartido.Mqtt;

/// <summary>Tipo de topic MQTT (ESPECIFICACION_TECNICA.md §3.1).</summary>
public enum TipoTopic
{
    Lecturas,
    Comandos,
    Estado
}

/// <summary>
/// Construye y lee los topics MQTT: <c>{prefijo}/{dispositivoId}/{lecturas|comandos|estado}</c>.
/// El dispositivoId se toma del topic para identificar el origen del mensaje (RF-16).
/// </summary>
public static class Topics
{
    public const string SufijoLecturas = "lecturas";
    public const string SufijoComandos = "comandos";
    public const string SufijoEstado = "estado";

    public static string Lecturas(string prefijo, string dispositivoId) => $"{prefijo}/{dispositivoId}/{SufijoLecturas}";

    public static string Comandos(string prefijo, string dispositivoId) => $"{prefijo}/{dispositivoId}/{SufijoComandos}";

    public static string Estado(string prefijo, string dispositivoId) => $"{prefijo}/{dispositivoId}/{SufijoEstado}";

    /// <summary>Suscripción de la web a las lecturas de todos los dispositivos.</summary>
    public static string SuscripcionLecturas(string prefijo) => $"{prefijo}/+/{SufijoLecturas}";

    /// <summary>Suscripción de la web al estado de todos los dispositivos.</summary>
    public static string SuscripcionEstado(string prefijo) => $"{prefijo}/+/{SufijoEstado}";

    /// <summary>
    /// Separa un topic recibido en dispositivoId y tipo. Devuelve false si el topic
    /// no tiene el formato esperado o no usa el prefijo indicado.
    /// </summary>
    public static bool IntentarLeer(string topic, string prefijo, out string dispositivoId, out TipoTopic tipo)
    {
        dispositivoId = "";
        tipo = default;

        var inicio = prefijo + "/";
        if (!topic.StartsWith(inicio, StringComparison.Ordinal))
        {
            return false;
        }

        // Lo que queda debe ser exactamente "{dispositivoId}/{sufijo}".
        var partes = topic[inicio.Length..].Split('/');
        if (partes.Length != 2 || partes[0].Length == 0)
        {
            return false;
        }

        TipoTopic? tipoLeido = partes[1] switch
        {
            SufijoLecturas => TipoTopic.Lecturas,
            SufijoComandos => TipoTopic.Comandos,
            SufijoEstado => TipoTopic.Estado,
            _ => null
        };
        if (tipoLeido is null)
        {
            return false;
        }

        dispositivoId = partes[0];
        tipo = tipoLeido.Value;
        return true;
    }
}
