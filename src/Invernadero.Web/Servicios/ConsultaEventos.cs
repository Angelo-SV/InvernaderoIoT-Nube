using Invernadero.Web.Datos;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>Evento de la bitácora listo para mostrar.</summary>
public record FilaEvento(string FechaLocal, string? ZonaNombre, string Descripcion);

/// <summary>
/// Consulta los últimos eventos de la bitácora (RF-24, nota N4), del más nuevo al más viejo,
/// con el nombre de su zona y la fecha en hora de Costa Rica.
/// </summary>
public class ConsultaEventos(InvernaderoDbContext db, HoraCostaRica hora)
{
    /// <param name="zonaId">Si se indica, solo los eventos de esa zona (Detalle de zona).</param>
    public async Task<IReadOnlyList<FilaEvento>> UltimosAsync(int cantidad, int? zonaId = null, CancellationToken ct = default)
    {
        var consulta = db.EventosSistema.AsNoTracking();
        if (zonaId is not null)
        {
            consulta = consulta.Where(e => e.ZonaId == zonaId);
        }

        var eventos = await (
                from e in consulta
                join z in db.Zonas on e.ZonaId equals z.Id into zonas
                from z in zonas.DefaultIfEmpty()
                orderby e.Id descending
                select new { e.FechaUtc, ZonaNombre = z == null ? null : z.Nombre, e.Descripcion })
            .Take(cantidad)
            .ToListAsync(ct);

        return eventos.Select(e => new FilaEvento(hora.Formatear(e.FechaUtc), e.ZonaNombre, e.Descripcion)).ToList();
    }
}
