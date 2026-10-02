using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Textos en español de los estados para la interfaz (RNF-02, RNF-05: nunca solo color).
/// Se usan igual en las páginas y en los mensajes de tiempo real, para que digan lo mismo.
/// </summary>
public static class TextosInterfaz
{
    public static string Conexion(EstadoConexion conexion) => conexion switch
    {
        EstadoConexion.EnLinea => "En línea",
        EstadoConexion.Desconectada => "Desconectada",
        _ => "Sin datos"
    };

    public static string Modo(ModoZona modo) => modo == ModoZona.Automatico ? "Automático" : "Manual";

    public static string Actuador(TipoActuador tipo) => tipo switch
    {
        TipoActuador.Riego => "Riego",
        TipoActuador.Ventilacion => "Ventilación",
        _ => "Iluminación"
    };

    public static string Encendido(bool encendido) => encendido ? "Encendido" : "Apagado";

    /// <summary>Texto del estado de un actuador, incluido el comando pendiente (RF-30).</summary>
    public static string EstadoActuador(EstadoActuador actuador) =>
        actuador.EstaPendiente ? "Pendiente…" : Encendido(actuador.Encendido);

    public static string Severidad(Severidad severidad) => severidad == Dominio.Severidad.Critica ? "Crítica" : "Advertencia";

    public static string TipoAlerta(TipoAlerta tipo) => tipo switch
    {
        Dominio.TipoAlerta.FueraDeRango => "Fuera de rango",
        Dominio.TipoAlerta.Desconexion => "Desconexión",
        _ => "Comando no confirmado"
    };

    public static string Variable(Variable variable) => variable switch
    {
        Dominio.Variable.Temperatura => "Temperatura",
        Dominio.Variable.HumedadAire => "Humedad del aire",
        Dominio.Variable.HumedadSuelo => "Humedad del suelo",
        _ => "Luz"
    };

    public static string Unidad(Variable variable) => variable switch
    {
        Dominio.Variable.Temperatura => "°C",
        Dominio.Variable.Luz => "lx",
        _ => "%"
    };

    /// <summary>"encender" o "apagar", como viaja en el comando MQTT y en la bitácora.</summary>
    public static string Accion(bool encender) => encender ? "encender" : "apagar";

    public static string Rango(EstadoRango estado) => estado switch
    {
        EstadoRango.Bajo => "Bajo el mínimo",
        EstadoRango.Alto => "Sobre el máximo",
        _ => "Normal"
    };

    /// <summary>Valor en minúsculas que viaja al navegador ("normal", "bajo", "alto").</summary>
    public static string RangoClave(EstadoRango estado) => estado.ToString().ToLowerInvariant();
}
