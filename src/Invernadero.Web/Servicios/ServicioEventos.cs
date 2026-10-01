using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Registra eventos en la bitácora (tabla EventoSistema, nota N4; RN-05 y RN-10)
/// y los envía al navegador para la lista "Últimos eventos" del panel (RF-24).
/// </summary>
public class ServicioEventos(
    InvernaderoDbContext db,
    TimeProvider reloj,
    EstadoZonasCache cache,
    INotificadorTiempoReal notificador)
{
    /// <param name="usuarioId">Usuario que hizo la acción; null significa "Sistema".</param>
    public async Task RegistrarAsync(
        TipoEvento tipo,
        string descripcion,
        int? zonaId = null,
        int? usuarioId = null,
        TipoActuador? actuador = null,
        string? accion = null,
        string? regla = null,
        double? valor = null,
        CancellationToken ct = default)
    {
        var evento = new EventoSistema
        {
            FechaUtc = reloj.GetUtcNow().UtcDateTime,
            Tipo = tipo,
            Descripcion = descripcion.Length > 300 ? descripcion[..300] : descripcion,
            ZonaId = zonaId,
            UsuarioId = usuarioId,
            Actuador = actuador,
            Accion = accion,
            Regla = regla,
            ValorObservado = valor
        };
        db.EventosSistema.Add(evento);
        await db.SaveChangesAsync(ct);

        await notificador.EventoAsync(evento, await ObtenerNombreZonaAsync(zonaId, ct), ct);
    }

    private async Task<string?> ObtenerNombreZonaAsync(int? zonaId, CancellationToken ct)
    {
        if (zonaId is null)
        {
            return null;
        }

        // Primero la caché (zonas activas); si la zona está inactiva, se busca en la BD.
        return cache.ObtenerInstantanea(zonaId.Value)?.Nombre
               ?? await db.Zonas.Where(z => z.Id == zonaId).Select(z => z.Nombre).FirstOrDefaultAsync(ct);
    }
}
