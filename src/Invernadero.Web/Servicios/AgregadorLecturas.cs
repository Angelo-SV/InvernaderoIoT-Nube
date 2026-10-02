using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Promedio de las lecturas dentro de una cubeta de tiempo.
/// Una variable en null significa que en esa cubeta no hubo lecturas (por ejemplo, zona desconectada).
/// </summary>
public record PuntoSerie(DateTime InicioUtc, double? Temperatura, double? HumedadAire, double? HumedadSuelo, double? Luz);

/// <summary>
/// Agrupa lecturas en cubetas de tiempo de igual tamaño (por ejemplo, 5 minutos) y calcula el promedio
/// de cada variable (RF-23, RF-25, RNF-08). Así una gráfica de 24 h tiene unos 288 puntos en vez de ~17 000.
/// Clase pura: recibe las lecturas y devuelve los puntos, sin base de datos ni reloj.
/// La reutilizan los reportes por rango de fechas en la Fase 6 (nota N8).
/// </summary>
public static class AgregadorLecturas
{
    /// <param name="desdeUtc">Inicio del periodo; se redondea hacia abajo al borde de una cubeta.</param>
    /// <param name="hastaUtc">Fin del periodo (exclusivo).</param>
    /// <param name="cubeta">Tamaño de cada cubeta.</param>
    public static IReadOnlyList<PuntoSerie> Agrupar(
        IEnumerable<Lectura> lecturas, DateTime desdeUtc, DateTime hastaUtc, TimeSpan cubeta)
    {
        var inicio = AlinearHaciaAbajo(desdeUtc, cubeta);
        var cantidad = (int)Math.Ceiling((hastaUtc - inicio).Ticks / (double)cubeta.Ticks);

        // Número de cubeta de cada lectura: cuántas cubetas completas hay desde el inicio.
        var grupos = lecturas
            .Where(l => l.FechaUtc >= inicio && l.FechaUtc < hastaUtc)
            .GroupBy(l => (int)((l.FechaUtc - inicio).Ticks / cubeta.Ticks))
            .ToDictionary(g => g.Key, g => g.ToList());

        var puntos = new List<PuntoSerie>(cantidad);
        for (var i = 0; i < cantidad; i++)
        {
            var inicioCubeta = inicio.AddTicks(cubeta.Ticks * i);
            if (grupos.TryGetValue(i, out var grupo))
            {
                // Redondeo "de escuela" (21.25 → 21.3), no el bancario que usa .NET por defecto.
                puntos.Add(new PuntoSerie(
                    inicioCubeta,
                    Math.Round(grupo.Average(l => l.Temperatura), 1, MidpointRounding.AwayFromZero),
                    Math.Round(grupo.Average(l => l.HumedadAire), 1, MidpointRounding.AwayFromZero),
                    Math.Round(grupo.Average(l => l.HumedadSuelo), 1, MidpointRounding.AwayFromZero),
                    Math.Round(grupo.Average(l => l.Luz), MidpointRounding.AwayFromZero)));
            }
            else
            {
                puntos.Add(new PuntoSerie(inicioCubeta, null, null, null, null));
            }
        }
        return puntos;
    }

    /// <summary>Redondea una fecha hacia abajo al borde de la cubeta (por ejemplo, 14:07 → 14:05 con cubetas de 5 min).</summary>
    public static DateTime AlinearHaciaAbajo(DateTime fechaUtc, TimeSpan cubeta) =>
        new(fechaUtc.Ticks - fechaUtc.Ticks % cubeta.Ticks, DateTimeKind.Utc);
}
