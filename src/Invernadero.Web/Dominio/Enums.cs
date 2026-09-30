namespace Invernadero.Web.Dominio;

// Enumeraciones del dominio (ESPECIFICACION_TECNICA.md §4.1).
// En la base de datos se guardan como texto para que sea legible.

public enum Rol
{
    Administrador,
    Operador
}

public enum ModoZona
{
    Automatico,
    Manual
}

public enum TipoActuador
{
    Riego,
    Ventilacion,
    Iluminacion
}

public enum Variable
{
    Temperatura,
    HumedadAire,
    HumedadSuelo,
    Luz
}

/// <summary>Estado de conexión de una zona. Solo vive en memoria (no se guarda en la BD).</summary>
public enum EstadoConexion
{
    SinDatos,
    EnLinea,
    Desconectada
}

public enum TipoAlerta
{
    FueraDeRango,
    Desconexion,
    ComandoNoConfirmado
}

public enum Severidad
{
    Advertencia,
    Critica
}

public enum EstadoAlerta
{
    Activa,
    Atendida
}

public enum OrigenAccion
{
    Manual,
    Automatica,
    Programada
}

public enum TipoEvento
{
    AccionManual,
    AccionAutomatica,
    RiegoProgramado,
    CambioModo,
    CambioConfiguracion,
    InicioSesion,
    CierreSesion,
    AlertaGenerada,
    AlertaAtendida,
    Conexion,
    ComandoNoConfirmado
}
