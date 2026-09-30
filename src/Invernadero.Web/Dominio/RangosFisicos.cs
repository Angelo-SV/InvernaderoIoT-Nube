namespace Invernadero.Web.Dominio;

/// <summary>
/// Rangos físicos válidos de cada variable (RN-03, RN-23).
/// Una lectura fuera de estos rangos se descarta; un perfil de cultivo debe quedar dentro de ellos.
/// Los límites son inclusivos.
/// </summary>
public static class RangosFisicos
{
    public const double TemperaturaMin = -10;
    public const double TemperaturaMax = 60;

    public const double HumedadMin = 0;
    public const double HumedadMax = 100;

    public const double LuzMin = 0;
    public const double LuzMax = 100_000;
}
