using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>Error de validación asociado a un campo del formulario.</summary>
/// <param name="Campo">Nombre de la propiedad de PerfilCultivo (por ejemplo "TempMin").</param>
public record ErrorCampo(string Campo, string Mensaje);

/// <summary>
/// Valida un perfil de cultivo (RF-09, RF-12, RN-02, RN-03, HU-06.1). Clase pura, sin base de datos:
/// - cada mínimo debe ser MENOR que su máximo;
/// - mínimos y máximos deben estar dentro de los rangos físicos válidos;
/// - la duración y la espera del riego deben estar en límites razonables.
/// </summary>
public static class ValidadorPerfil
{
    public const int LongitudMaximaNombre = 50;
    public const int DuracionRiegoMinima = 1;
    public const int DuracionRiegoMaxima = 60;
    public const int EsperaRiegoMinima = 0;
    public const int EsperaRiegoMaxima = 1440; // 24 horas

    public static IReadOnlyList<ErrorCampo> Validar(PerfilCultivo perfil)
    {
        var errores = new List<ErrorCampo>();

        if (string.IsNullOrWhiteSpace(perfil.Nombre))
        {
            errores.Add(new(nameof(PerfilCultivo.Nombre), "El nombre es obligatorio."));
        }
        else if (perfil.Nombre.Trim().Length > LongitudMaximaNombre)
        {
            errores.Add(new(nameof(PerfilCultivo.Nombre), $"El nombre admite hasta {LongitudMaximaNombre} caracteres."));
        }

        ValidarRango(errores, nameof(PerfilCultivo.TempMin), nameof(PerfilCultivo.TempMax), "temperatura",
            perfil.TempMin, perfil.TempMax, RangosFisicos.TemperaturaMin, RangosFisicos.TemperaturaMax, "°C");
        ValidarRango(errores, nameof(PerfilCultivo.HumAireMin), nameof(PerfilCultivo.HumAireMax), "humedad del aire",
            perfil.HumAireMin, perfil.HumAireMax, RangosFisicos.HumedadMin, RangosFisicos.HumedadMax, "%");
        ValidarRango(errores, nameof(PerfilCultivo.HumSueloMin), nameof(PerfilCultivo.HumSueloMax), "humedad del suelo",
            perfil.HumSueloMin, perfil.HumSueloMax, RangosFisicos.HumedadMin, RangosFisicos.HumedadMax, "%");
        ValidarRango(errores, nameof(PerfilCultivo.LuzMin), nameof(PerfilCultivo.LuzMax), "luz",
            perfil.LuzMin, perfil.LuzMax, RangosFisicos.LuzMin, RangosFisicos.LuzMax, "lx");

        if (perfil.DuracionRiegoMin is < DuracionRiegoMinima or > DuracionRiegoMaxima)
        {
            errores.Add(new(nameof(PerfilCultivo.DuracionRiegoMin),
                $"La duración del riego debe estar entre {DuracionRiegoMinima} y {DuracionRiegoMaxima} minutos."));
        }

        if (perfil.EsperaRiegoMin is < EsperaRiegoMinima or > EsperaRiegoMaxima)
        {
            errores.Add(new(nameof(PerfilCultivo.EsperaRiegoMin),
                $"La espera entre riegos debe estar entre {EsperaRiegoMinima} y {EsperaRiegoMaxima} minutos."));
        }

        return errores;
    }

    private static void ValidarRango(
        List<ErrorCampo> errores, string campoMin, string campoMax, string variable,
        double minimo, double maximo, double fisicoMin, double fisicoMax, string unidad)
    {
        var fueraDeRango = false;

        // RN-03: dentro de los rangos físicos válidos (límites inclusivos).
        if (minimo < fisicoMin || minimo > fisicoMax)
        {
            errores.Add(new(campoMin, $"La {variable} mínima debe estar entre {fisicoMin} y {fisicoMax} {unidad}."));
            fueraDeRango = true;
        }
        if (maximo < fisicoMin || maximo > fisicoMax)
        {
            errores.Add(new(campoMax, $"La {variable} máxima debe estar entre {fisicoMin} y {fisicoMax} {unidad}."));
            fueraDeRango = true;
        }

        // RN-03 / HU-06.1: el mínimo debe ser menor que el máximo.
        if (!fueraDeRango && minimo >= maximo)
        {
            errores.Add(new(campoMax, $"La {variable} máxima debe ser mayor que la mínima."));
        }
    }
}
