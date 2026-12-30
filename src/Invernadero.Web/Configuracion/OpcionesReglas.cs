namespace Invernadero.Web.Configuracion;

/// <summary>
/// Sección "Reglas" de appsettings.json: parámetros del motor de reglas,
/// del supervisor y de las alertas. Los valores por defecto son los de la especificación.
/// </summary>
public class OpcionesReglas
{
    public const string Seccion = "Reglas";

    /// <summary>La ventilación se apaga cuando la temperatura baja estos °C por debajo del máximo (RN-08).</summary>
    public double HisteresisVentilacionC { get; set; } = 2;

    /// <summary>La iluminación se apaga cuando la luz supera el mínimo más este margen en lx (RN-09).</summary>
    public double MargenLuzLx { get; set; } = 100;

    /// <summary>Inicio de la franja horaria de iluminación, en hora de Costa Rica (RN-09, nota N9).</summary>
    public TimeOnly HoraInicioLuz { get; set; } = new(6, 0);

    /// <summary>Fin de la franja horaria de iluminación, en hora de Costa Rica (RN-09, nota N9).</summary>
    public TimeOnly HoraFinLuz { get; set; } = new(18, 0);

    /// <summary>Un riego encendido manualmente se apaga solo al cumplir estos minutos (RN-13, RN-14, nota N5).</summary>
    public int DuracionMaximaRiegoManualMin { get; set; } = 10;

    /// <summary>Segundos sin lecturas para marcar una zona como Desconectada (RF-18, RN-19).</summary>
    public int SegundosSinLecturasParaDesconexion { get; set; } = 60;

    /// <summary>Segundos que se espera la confirmación de un comando (RF-30).</summary>
    public int SegundosTimeoutComando { get; set; } = 10;

    /// <summary>Desviación de temperatura (°C) a partir de la cual la alerta es Crítica (RN-16).</summary>
    public double DesviacionCriticaTemperaturaC { get; set; } = 5;

    /// <summary>Desviación de humedad (puntos porcentuales) a partir de la cual la alerta es Crítica (RN-16).</summary>
    public double DesviacionCriticaHumedadPts { get; set; } = 15;

    /// <summary>
    /// Minutos después de su hora en los que todavía se ejecuta un riego programado (HU-22).
    /// Pasado ese tiempo se omite y no se recupera ese día (decisión del usuario, Fase 6).
    /// </summary>
    public int MinutosVentanaRiegoProgramado { get; set; } = 5;

    /// <summary>
    /// Minutos que una zona puede estar en Manual antes de volver sola a Automático. 0 = sin límite.
    /// Se usa en la versión publicada, para que un visitante no deje una zona detenida (CLAUDE.md §11).
    /// </summary>
    public int MinutosMaximoModoManual { get; set; }
}
