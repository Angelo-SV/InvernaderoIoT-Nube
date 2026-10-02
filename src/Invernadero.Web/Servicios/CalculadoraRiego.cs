using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Cálculos de riego para los reportes (RF-44, RF-45, HU-20, HU-23). Clase pura: recibe datos y devuelve números.
/// </summary>
public static class CalculadoraRiego
{
    /// <summary>
    /// Minutos de riego dentro de un periodo del reporte. Cada periodo de riego se recorta al rango
    /// [desde, hasta); un periodo todavía abierto (riego encendido) cuenta hasta "ahora".
    /// </summary>
    public static double MinutosDeRiego(IEnumerable<PeriodoRiego> periodos, DateTime desdeUtc, DateTime hastaUtc, DateTime ahoraUtc)
    {
        var total = 0.0;
        foreach (var periodo in periodos)
        {
            var inicio = periodo.InicioUtc > desdeUtc ? periodo.InicioUtc : desdeUtc;
            var fin = periodo.FinUtc ?? ahoraUtc;
            if (fin > hastaUtc)
            {
                fin = hastaUtc;
            }

            if (fin > inicio)
            {
                total += (fin - inicio).TotalMinutes;
            }
        }
        return total;
    }

    /// <summary>Consumo estimado de agua: minutos de riego × caudal de la zona en L/min (RF-45, nota N6).</summary>
    public static double Litros(double minutosDeRiego, double caudalLitrosPorMinuto) => minutosDeRiego * caudalLitrosPorMinuto;
}
