using System.Globalization;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>Alerta que corresponde generar para una variable fuera de rango.</summary>
/// <param name="Umbral">El límite que se cruzó: el mínimo si el valor está debajo, el máximo si está encima.</param>
public record AlertaEvaluada(Variable Variable, double Valor, double Umbral, Severidad Severidad, string Mensaje);

/// <summary>
/// Decide qué alertas de "fuera de rango" corresponden a una lectura (RF-36, RN-15, RN-16,
/// ESPECIFICACION_TECNICA.md §5.6). Clase pura: no guarda nada ni consulta la base de datos.
///
/// - Una variable genera alerta si sale del rango del perfil (los límites son válidos).
/// - Severidad (RN-16): Crítica si se aleja MÁS de 5 °C (temperatura) o 15 puntos (humedades)
///   del límite; si no, Advertencia. La luz siempre es Advertencia (RN-16 no define crítica para ella).
/// - La luz solo se evalúa en la franja de luz natural (06:00-18:00 hora de Costa Rica), porque de noche
///   siempre está bajo el mínimo (decisión del usuario, Fase 5).
/// </summary>
public static class EvaluadorAlertas
{
    public static IReadOnlyList<AlertaEvaluada> Evaluar(
        PerfilZona perfil, LecturaActual lectura, OpcionesReglas opciones, TimeOnly horaLocal)
    {
        var alertas = new List<AlertaEvaluada>();

        Agregar(alertas, Variable.Temperatura, "Temperatura", "°C", lectura.Temperatura,
            perfil.TempMin, perfil.TempMax, opciones.DesviacionCriticaTemperaturaC);
        Agregar(alertas, Variable.HumedadAire, "Humedad del aire", "%", lectura.HumedadAire,
            perfil.HumAireMin, perfil.HumAireMax, opciones.DesviacionCriticaHumedadPts);
        Agregar(alertas, Variable.HumedadSuelo, "Humedad del suelo", "%", lectura.HumedadSuelo,
            perfil.HumSueloMin, perfil.HumSueloMax, opciones.DesviacionCriticaHumedadPts);

        var esDeDia = horaLocal >= opciones.HoraInicioLuz && horaLocal < opciones.HoraFinLuz;
        if (esDeDia)
        {
            Agregar(alertas, Variable.Luz, "Luz", "lx", lectura.Luz,
                perfil.LuzMin, perfil.LuzMax, desviacionCritica: null);
        }

        return alertas;
    }

    /// <param name="desviacionCritica">Desviación a partir de la cual es Crítica; null = siempre Advertencia.</param>
    private static void Agregar(
        List<AlertaEvaluada> alertas, Variable variable, string nombre, string unidad,
        double valor, double minimo, double maximo, double? desviacionCritica)
    {
        var rango = ClasificadorRangos.Clasificar(valor, minimo, maximo);
        if (rango == EstadoRango.Normal)
        {
            return;
        }

        var umbral = rango == EstadoRango.Bajo ? minimo : maximo;
        var desviacion = Math.Abs(valor - umbral);
        var severidad = desviacionCritica is not null && desviacion > desviacionCritica
            ? Severidad.Critica
            : Severidad.Advertencia;

        var mensaje = rango == EstadoRango.Alto
            ? $"{nombre} {N(valor)} {unidad} supera el máximo de {N(umbral)} {unidad}"
            : $"{nombre} {N(valor)} {unidad} está bajo el mínimo de {N(umbral)} {unidad}";

        alertas.Add(new AlertaEvaluada(variable, valor, umbral, severidad, mensaje));
    }

    private static string N(double valor) => valor.ToString("#,0.#", CultureInfo.InvariantCulture);
}
