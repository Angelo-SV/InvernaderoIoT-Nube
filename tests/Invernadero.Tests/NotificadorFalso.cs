using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>
/// Reemplazo del notificador de SignalR para las pruebas: no envía nada,
/// solo anota cada llamada para poder revisarla después.
/// </summary>
public class NotificadorFalso : INotificadorTiempoReal
{
    public record LlamadaLectura(int ZonaId, LecturaActual Lectura, EstadosRango Rangos);
    public record LlamadaEstadoZona(int ZonaId, EstadoConexion Conexion, ModoZona Modo);
    public record LlamadaActuador(int ZonaId, TipoActuador Tipo, bool Encendido, bool Pendiente);
    public record LlamadaEvento(EventoSistema Evento, string? ZonaNombre);

    public List<LlamadaLectura> Lecturas { get; } = [];
    public List<LlamadaEstadoZona> EstadosZona { get; } = [];
    public List<LlamadaActuador> Actuadores { get; } = [];
    public List<LlamadaEvento> Eventos { get; } = [];
    public List<(int ZonaId, TipoActuador Tipo, string Mensaje)> ComandosFallidos { get; } = [];
    public List<int> TotalesAlertas { get; } = [];

    public Task AlertasActivasAsync(int total, CancellationToken ct = default)
    {
        lock (TotalesAlertas) { TotalesAlertas.Add(total); }
        return Task.CompletedTask;
    }

    public Task ComandoFallidoAsync(int zonaId, TipoActuador tipo, string mensaje, CancellationToken ct = default)
    {
        lock (ComandosFallidos) { ComandosFallidos.Add((zonaId, tipo, mensaje)); }
        return Task.CompletedTask;
    }

    public Task LecturaAsync(int zonaId, LecturaActual lectura, EstadosRango rangos, CancellationToken ct = default)
    {
        lock (Lecturas) { Lecturas.Add(new(zonaId, lectura, rangos)); }
        return Task.CompletedTask;
    }

    public Task EstadoZonaAsync(int zonaId, EstadoConexion conexion, ModoZona modo, CancellationToken ct = default)
    {
        lock (EstadosZona) { EstadosZona.Add(new(zonaId, conexion, modo)); }
        return Task.CompletedTask;
    }

    public Task ActuadorAsync(int zonaId, TipoActuador tipo, bool encendido, bool pendiente, CancellationToken ct = default)
    {
        lock (Actuadores) { Actuadores.Add(new(zonaId, tipo, encendido, pendiente)); }
        return Task.CompletedTask;
    }

    public Task EventoAsync(EventoSistema evento, string? zonaNombre, CancellationToken ct = default)
    {
        lock (Eventos) { Eventos.Add(new(evento, zonaNombre)); }
        return Task.CompletedTask;
    }
}
