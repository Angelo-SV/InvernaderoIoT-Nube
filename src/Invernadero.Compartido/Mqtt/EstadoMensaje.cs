namespace Invernadero.Compartido.Mqtt;

/// <summary>
/// Estado real de los actuadores que publica el dispositivo en <c>{prefijo}/{dispositivoId}/estado</c>
/// tras cada comando, al conectarse y cada 30 s (RF-17, RF-47).
/// </summary>
/// <example>{ "dispositivoId": "esp32-zona1", "comandoId": null, "riego": true, "ventilacion": false, "iluminacion": true }</example>
public class EstadoMensaje
{
    public required string DispositivoId { get; init; }

    /// <summary>Id del comando al que responde; null si es un envío al conectarse o periódico.</summary>
    public string? ComandoId { get; init; }

    public required bool Riego { get; init; }

    public required bool Ventilacion { get; init; }

    public required bool Iluminacion { get; init; }
}
