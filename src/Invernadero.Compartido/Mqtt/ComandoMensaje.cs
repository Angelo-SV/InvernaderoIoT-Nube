namespace Invernadero.Compartido.Mqtt;

/// <summary>
/// Comando que la web publica en <c>{prefijo}/{dispositivoId}/comandos</c> (RF-29).
/// </summary>
/// <example>{ "comandoId": "c2f1a9e0-...", "actuador": "riego", "accion": "encender" }</example>
public class ComandoMensaje
{
    /// <summary>Identificador único; el dispositivo lo devuelve en su mensaje de estado para confirmar.</summary>
    public required string ComandoId { get; init; }

    /// <summary>Uno de <see cref="ValoresComando.Riego"/>, <see cref="ValoresComando.Ventilacion"/> o <see cref="ValoresComando.Iluminacion"/>.</summary>
    public required string Actuador { get; init; }

    /// <summary><see cref="ValoresComando.Encender"/> o <see cref="ValoresComando.Apagar"/>.</summary>
    public required string Accion { get; init; }
}

/// <summary>Valores de texto permitidos en los comandos.</summary>
public static class ValoresComando
{
    public const string Riego = "riego";
    public const string Ventilacion = "ventilacion";
    public const string Iluminacion = "iluminacion";

    public const string Encender = "encender";
    public const string Apagar = "apagar";
}
