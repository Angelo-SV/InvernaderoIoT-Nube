using System.Globalization;
using System.Text;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>Historial de una variable listo para la gráfica (RF-43, HU-19).</summary>
public record ResultadoHistorial(
    string ZonaNombre,
    string Unidad,
    IReadOnlyList<string> Etiquetas,
    IReadOnlyList<double?> Serie,
    double MinimoPerfil,
    double MaximoPerfil,
    TimeSpan Cubeta)
{
    public bool HayDatos => Serie.Any(v => v is not null);
}

/// <summary>Promedio, mínimo y máximo de una variable; null si no hubo lecturas.</summary>
public record EstadisticaVariable(double? Promedio, double? Minimo, double? Maximo);

/// <summary>Una fila del resumen por zona (RF-44, RF-45, HU-20, HU-23).</summary>
public record FilaResumen(
    string Zona,
    bool Activa,
    int Lecturas,
    EstadisticaVariable Temperatura,
    EstadisticaVariable HumedadAire,
    EstadisticaVariable HumedadSuelo,
    EstadisticaVariable Luz,
    double MinutosRiego,
    int Alertas,
    double CaudalLitrosPorMinuto,
    double Litros);

/// <summary>
/// Consultas de la pantalla Reportes (M8, ESPECIFICACION_TECNICA.md §7):
/// - historial de una variable por rango de fechas, agregado en cubetas (RF-43, RF-25, nota N8);
/// - resumen por zona y periodo con minutos de riego, alertas y litros (RF-44, RF-45);
/// - exportación CSV de las lecturas (RF-43, nota N2).
/// Las fechas que elige el usuario son días completos en hora de Costa Rica (RNF-19).
/// </summary>
public class ServicioReportes(InvernaderoDbContext db, HoraCostaRica hora, TimeProvider reloj)
{
    public const int DiasMaximos = 31;

    /// <summary>Revisa el rango de fechas. Devuelve el mensaje de error o null si es válido.</summary>
    public static string? ValidarRango(DateOnly desde, DateOnly hasta)
    {
        if (desde > hasta)
        {
            return "La fecha \"desde\" no puede ser posterior a la fecha \"hasta\".";
        }
        if (hasta.DayNumber - desde.DayNumber + 1 > DiasMaximos)
        {
            return $"El rango máximo es de {DiasMaximos} días.";
        }
        return null;
    }

    /// <summary>Tamaño de cubeta según el rango (spec §7): hasta 2 días, 5 minutos; más, 1 hora.</summary>
    public static TimeSpan ElegirCubeta(DateTime desdeUtc, DateTime hastaUtc) =>
        hastaUtc - desdeUtc <= TimeSpan.FromDays(2) ? TimeSpan.FromMinutes(5) : TimeSpan.FromHours(1);

    /// <summary>Historial de una variable de una zona (RF-43, HU-19). Null si la zona no existe.</summary>
    public async Task<ResultadoHistorial?> HistorialAsync(
        int zonaId, Variable variable, DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        var zona = await db.Zonas.AsNoTracking().Include(z => z.PerfilCultivo)
            .SingleOrDefaultAsync(z => z.Id == zonaId, ct);
        if (zona is null)
        {
            return null;
        }

        var (desdeUtc, hastaUtc) = RangoUtc(desde, hasta);
        var cubeta = ElegirCubeta(desdeUtc, hastaUtc);

        // Solo las columnas necesarias; la consulta usa el índice (ZonaId, FechaUtc) (RNF-08).
        var lecturas = await db.Lecturas.AsNoTracking()
            .Where(l => l.ZonaId == zonaId && l.FechaUtc >= desdeUtc && l.FechaUtc < hastaUtc)
            .Select(l => new Lectura
            {
                FechaUtc = l.FechaUtc,
                Temperatura = l.Temperatura,
                HumedadAire = l.HumedadAire,
                HumedadSuelo = l.HumedadSuelo,
                Luz = l.Luz
            })
            .ToListAsync(ct);

        var puntos = AgregadorLecturas.Agrupar(lecturas, desdeUtc, hastaUtc, cubeta);
        var p = zona.PerfilCultivo!;
        var (minimo, maximo) = variable switch
        {
            Variable.Temperatura => (p.TempMin, p.TempMax),
            Variable.HumedadAire => (p.HumAireMin, p.HumAireMax),
            Variable.HumedadSuelo => (p.HumSueloMin, p.HumSueloMax),
            _ => (p.LuzMin, p.LuzMax)
        };

        return new ResultadoHistorial(
            zona.Nombre,
            TextosInterfaz.Unidad(variable),
            puntos.Select(x => hora.DesdeUtc(x.InicioUtc).ToString("dd/MM HH:mm")).ToList(),
            puntos.Select(x => variable switch
            {
                Variable.Temperatura => x.Temperatura,
                Variable.HumedadAire => x.HumedadAire,
                Variable.HumedadSuelo => x.HumedadSuelo,
                _ => x.Luz
            }).ToList(),
            minimo,
            maximo,
            cubeta);
    }

    /// <summary>
    /// Resumen por zona del periodo (RF-44, RF-45, HU-20, HU-23): promedio, mínimo y máximo por variable,
    /// minutos de riego, cantidad de alertas y litros estimados. Incluye todas las zonas.
    /// </summary>
    public async Task<IReadOnlyList<FilaResumen>> ResumenAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        var (desdeUtc, hastaUtc) = RangoUtc(desde, hasta);
        var ahoraUtc = reloj.GetUtcNow().UtcDateTime;

        var zonas = await db.Zonas.AsNoTracking().OrderBy(z => z.Nombre).ToListAsync(ct);

        // Promedio, mínimo y máximo calculados en la base de datos (GROUP BY).
        var estadisticas = await db.Lecturas.AsNoTracking()
            .Where(l => l.FechaUtc >= desdeUtc && l.FechaUtc < hastaUtc)
            .GroupBy(l => l.ZonaId)
            .Select(g => new
            {
                ZonaId = g.Key,
                Cantidad = g.Count(),
                TempProm = g.Average(l => l.Temperatura), TempMin = g.Min(l => l.Temperatura), TempMax = g.Max(l => l.Temperatura),
                AireProm = g.Average(l => l.HumedadAire), AireMin = g.Min(l => l.HumedadAire), AireMax = g.Max(l => l.HumedadAire),
                SueloProm = g.Average(l => l.HumedadSuelo), SueloMin = g.Min(l => l.HumedadSuelo), SueloMax = g.Max(l => l.HumedadSuelo),
                LuzProm = g.Average(l => l.Luz), LuzMin = g.Min(l => l.Luz), LuzMax = g.Max(l => l.Luz)
            })
            .ToDictionaryAsync(x => x.ZonaId, ct);

        // Periodos de riego que se cruzan con el rango (pocos registros; se recortan en C#).
        var periodos = await db.PeriodosRiego.AsNoTracking()
            .Where(p => p.InicioUtc < hastaUtc && (p.FinUtc == null || p.FinUtc > desdeUtc))
            .ToListAsync(ct);

        var alertas = await db.Alertas.AsNoTracking()
            .Where(a => a.FechaCreacionUtc >= desdeUtc && a.FechaCreacionUtc < hastaUtc)
            .GroupBy(a => a.ZonaId)
            .Select(g => new { ZonaId = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.ZonaId, x => x.Cantidad, ct);

        var filas = new List<FilaResumen>();
        foreach (var zona in zonas)
        {
            estadisticas.TryGetValue(zona.Id, out var e);
            var minutos = CalculadoraRiego.MinutosDeRiego(periodos.Where(p => p.ZonaId == zona.Id), desdeUtc, hastaUtc, ahoraUtc);

            filas.Add(new FilaResumen(
                zona.Nombre,
                zona.Activa,
                e?.Cantidad ?? 0,
                Estadistica(e?.TempProm, e?.TempMin, e?.TempMax),
                Estadistica(e?.AireProm, e?.AireMin, e?.AireMax),
                Estadistica(e?.SueloProm, e?.SueloMin, e?.SueloMax),
                Estadistica(e?.LuzProm, e?.LuzMin, e?.LuzMax),
                Redondear(minutos)!.Value,
                alertas.GetValueOrDefault(zona.Id),
                zona.CaudalLitrosPorMinuto,
                Redondear(CalculadoraRiego.Litros(minutos, zona.CaudalLitrosPorMinuto))!.Value));
        }
        return filas;
    }

    /// <summary>
    /// Escribe las lecturas de una zona en formato CSV (RF-43, nota N2, spec §7):
    /// columnas FechaHoraCostaRica, Zona, Temperatura, HumedadAire, HumedadSuelo, Luz; UTF-8 con BOM
    /// (para que Excel muestre bien las tildes), separador coma y punto decimal.
    /// Se escribe fila por fila, sin cargar todas las lecturas en memoria.
    /// </summary>
    public async Task EscribirCsvAsync(int zonaId, DateOnly desde, DateOnly hasta, Stream salida, CancellationToken ct = default)
    {
        var zona = await db.Zonas.AsNoTracking().SingleAsync(z => z.Id == zonaId, ct);
        var (desdeUtc, hastaUtc) = RangoUtc(desde, hasta);
        var nombreZona = "\"" + zona.Nombre.Replace("\"", "\"\"") + "\"";
        var inv = CultureInfo.InvariantCulture;

        await using var escritor = new StreamWriter(salida, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true)
        {
            NewLine = "\r\n"
        };
        await escritor.WriteLineAsync("FechaHoraCostaRica,Zona,Temperatura,HumedadAire,HumedadSuelo,Luz");

        var lecturas = db.Lecturas.AsNoTracking()
            .Where(l => l.ZonaId == zonaId && l.FechaUtc >= desdeUtc && l.FechaUtc < hastaUtc)
            .OrderBy(l => l.FechaUtc)
            .AsAsyncEnumerable();

        await foreach (var l in lecturas.WithCancellation(ct))
        {
            await escritor.WriteLineAsync(string.Join(',',
                hora.DesdeUtc(l.FechaUtc).ToString("yyyy-MM-dd HH:mm:ss", inv),
                nombreZona,
                l.Temperatura.ToString(inv),
                l.HumedadAire.ToString(inv),
                l.HumedadSuelo.ToString(inv),
                l.Luz.ToString(inv)));
        }
        await escritor.FlushAsync(ct);
    }

    /// <summary>
    /// Convierte días de Costa Rica a un rango UTC [desde 00:00, hasta+1 00:00).
    /// El final no pasa de "ahora", para no dibujar horas futuras vacías.
    /// </summary>
    private (DateTime DesdeUtc, DateTime HastaUtc) RangoUtc(DateOnly desde, DateOnly hasta)
    {
        var desdeUtc = hora.InicioDelDiaEnUtc(desde);
        var hastaUtc = hora.InicioDelDiaEnUtc(hasta.AddDays(1));
        var ahoraUtc = reloj.GetUtcNow().UtcDateTime;
        if (hastaUtc > ahoraUtc && ahoraUtc > desdeUtc)
        {
            hastaUtc = ahoraUtc;
        }
        return (desdeUtc, hastaUtc);
    }

    private static EstadisticaVariable Estadistica(double? promedio, double? minimo, double? maximo) =>
        new(Redondear(promedio), Redondear(minimo), Redondear(maximo));

    /// <summary>Un decimal, con redondeo "de escuela" (21.25 → 21.3).</summary>
    private static double? Redondear(double? valor) => valor is null ? null : Math.Round(valor.Value, 1, MidpointRounding.AwayFromZero);
}
