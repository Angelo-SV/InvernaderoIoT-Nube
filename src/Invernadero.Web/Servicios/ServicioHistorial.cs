using Invernadero.Web.Datos;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Consulta el historial de lecturas de una zona para las gráficas (RF-23, RF-25).
/// La consulta usa el índice (ZonaId, FechaUtc) y el promedio por cubeta se calcula en C# (spec §7).
/// </summary>
public class ServicioHistorial(InvernaderoDbContext db, TimeProvider reloj)
{
    public static readonly TimeSpan Cubeta24Horas = TimeSpan.FromMinutes(5);

    /// <summary>Últimas 24 horas de una zona en cubetas de 5 minutos (unos 288 puntos).</summary>
    public async Task<IReadOnlyList<PuntoSerie>> Ultimas24HorasAsync(int zonaId, CancellationToken ct = default)
    {
        var hastaUtc = reloj.GetUtcNow().UtcDateTime;
        var desdeUtc = AgregadorLecturas.AlinearHaciaAbajo(hastaUtc.AddHours(-24), Cubeta24Horas);

        var lecturas = await db.Lecturas
            .AsNoTracking()
            .Where(l => l.ZonaId == zonaId && l.FechaUtc >= desdeUtc && l.FechaUtc < hastaUtc)
            .ToListAsync(ct);

        return AgregadorLecturas.Agrupar(lecturas, desdeUtc, hastaUtc, Cubeta24Horas);
    }
}
