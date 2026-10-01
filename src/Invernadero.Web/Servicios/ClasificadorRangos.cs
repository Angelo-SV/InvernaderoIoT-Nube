namespace Invernadero.Web.Servicios;

/// <summary>Posición de un valor respecto al rango ideal del perfil.</summary>
public enum EstadoRango
{
    Normal,
    Bajo,
    Alto
}

/// <summary>Estado de rango de las 4 variables de una lectura.</summary>
public record EstadosRango(EstadoRango Temperatura, EstadoRango HumedadAire, EstadoRango HumedadSuelo, EstadoRango Luz);

/// <summary>
/// Compara una lectura con los rangos del perfil de cultivo para resaltar en el panel
/// los valores fuera de rango (RF-22). Clase pura: sin base de datos ni reloj.
/// Los límites son inclusivos: un valor igual al mínimo o al máximo es Normal.
/// </summary>
public static class ClasificadorRangos
{
    public static EstadosRango Clasificar(PerfilZona perfil, LecturaActual lectura) => new(
        Clasificar(lectura.Temperatura, perfil.TempMin, perfil.TempMax),
        Clasificar(lectura.HumedadAire, perfil.HumAireMin, perfil.HumAireMax),
        Clasificar(lectura.HumedadSuelo, perfil.HumSueloMin, perfil.HumSueloMax),
        Clasificar(lectura.Luz, perfil.LuzMin, perfil.LuzMax));

    public static EstadoRango Clasificar(double valor, double minimo, double maximo) =>
        valor < minimo ? EstadoRango.Bajo
        : valor > maximo ? EstadoRango.Alto
        : EstadoRango.Normal;
}
