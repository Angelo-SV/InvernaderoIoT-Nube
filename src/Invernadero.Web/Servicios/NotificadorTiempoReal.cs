using Invernadero.Web.Dominio;
using Invernadero.Web.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Envía al navegador los cambios en tiempo real (RF-21, ESPECIFICACION_TECNICA.md §5.7).
/// Es una interfaz para poder reemplazarla por un "falso" en las pruebas.
/// </summary>
public interface INotificadorTiempoReal
{
    /// <summary>Nueva lectura de una zona, con el estado de rango de cada variable (RF-22).</summary>
    Task LecturaAsync(int zonaId, LecturaActual lectura, EstadosRango rangos, CancellationToken ct = default);

    /// <summary>Cambio de conexión o de modo de una zona.</summary>
    Task EstadoZonaAsync(int zonaId, EstadoConexion conexion, ModoZona modo, CancellationToken ct = default);

    /// <summary>Cambio de estado de un actuador.</summary>
    Task ActuadorAsync(int zonaId, TipoActuador tipo, bool encendido, bool pendiente, CancellationToken ct = default);

    /// <summary>Nuevo evento de la bitácora (RF-24).</summary>
    Task EventoAsync(EventoSistema evento, string? zonaNombre, CancellationToken ct = default);

    /// <summary>Un comando no fue confirmado por el dispositivo a tiempo (RF-30).</summary>
    Task ComandoFallidoAsync(int zonaId, TipoActuador tipo, string mensaje, CancellationToken ct = default);

    /// <summary>Nuevo total de alertas activas, para el contador del encabezado (RF-42).</summary>
    Task AlertasActivasAsync(int total, CancellationToken ct = default);
}

/// <summary>
/// Implementación con SignalR: envía cada mensaje a todos los navegadores conectados al InvernaderoHub.
/// Las propiedades viajan en camelCase. Las fechas se envían ya en hora de Costa Rica (RNF-19)
/// y los estados con su texto en español, para que el JavaScript solo tenga que mostrarlos.
/// </summary>
public class NotificadorTiempoReal(IHubContext<InvernaderoHub> hub, HoraCostaRica hora) : INotificadorTiempoReal
{
    public Task LecturaAsync(int zonaId, LecturaActual lectura, EstadosRango rangos, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("lectura", new
        {
            zonaId,
            fechaLocal = hora.FormatearHora(lectura.FechaUtc),
            temperatura = lectura.Temperatura,
            humedadAire = lectura.HumedadAire,
            humedadSuelo = lectura.HumedadSuelo,
            luz = lectura.Luz,
            fueraDeRango = new
            {
                temperatura = TextosInterfaz.RangoClave(rangos.Temperatura),
                humedadAire = TextosInterfaz.RangoClave(rangos.HumedadAire),
                humedadSuelo = TextosInterfaz.RangoClave(rangos.HumedadSuelo),
                luz = TextosInterfaz.RangoClave(rangos.Luz)
            }
        }, ct);

    public Task EstadoZonaAsync(int zonaId, EstadoConexion conexion, ModoZona modo, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("estadoZona", new
        {
            zonaId,
            conexion = conexion.ToString(),
            conexionTexto = TextosInterfaz.Conexion(conexion),
            modo = modo.ToString(),
            modoTexto = TextosInterfaz.Modo(modo)
        }, ct);

    public Task ActuadorAsync(int zonaId, TipoActuador tipo, bool encendido, bool pendiente, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("actuador", new
        {
            zonaId,
            tipo = tipo.ToString(),
            encendido,
            pendiente,
            texto = pendiente ? "Pendiente…" : TextosInterfaz.Encendido(encendido)
        }, ct);

    public Task EventoAsync(EventoSistema evento, string? zonaNombre, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("evento", new
        {
            fechaLocal = hora.Formatear(evento.FechaUtc),
            zonaId = evento.ZonaId,
            zonaNombre,
            descripcion = evento.Descripcion
        }, ct);

    public Task ComandoFallidoAsync(int zonaId, TipoActuador tipo, string mensaje, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("comandoFallido", new { zonaId, tipo = tipo.ToString(), mensaje }, ct);

    public Task AlertasActivasAsync(int total, CancellationToken ct = default) =>
        hub.Clients.All.SendAsync("alertasActivas", new { total }, ct);
}
