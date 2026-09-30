namespace Invernadero.Compartido.Mqtt;

/// <summary>
/// Lectura que publica un dispositivo cada 5 s en <c>{prefijo}/{dispositivoId}/lecturas</c>.
/// Todos los campos son obligatorios: si falta uno, el JSON se rechaza (RF-14).
/// </summary>
/// <example>{ "dispositivoId": "esp32-zona1", "temperatura": 26.4, "humedadAire": 68.0, "humedadSuelo": 41.0, "luz": 820.0 }</example>
public class LecturaMensaje
{
    public required string DispositivoId { get; init; }

    /// <summary>°C</summary>
    public required double Temperatura { get; init; }

    /// <summary>%</summary>
    public required double HumedadAire { get; init; }

    /// <summary>%</summary>
    public required double HumedadSuelo { get; init; }

    /// <summary>lx</summary>
    public required double Luz { get; init; }
}
