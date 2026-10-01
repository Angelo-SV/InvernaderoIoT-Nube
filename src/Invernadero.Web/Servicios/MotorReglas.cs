using System.Globalization;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>Estado de un actuador que necesita el motor: si está encendido y si espera confirmación.</summary>
public record EstadoActuadorReglas(bool Encendido, bool Pendiente);

/// <summary>Todo lo que el motor necesita saber para decidir. No hay base de datos ni reloj dentro del motor.</summary>
/// <param name="HoraLocal">Hora del día en Costa Rica, para la franja de iluminación (nota N9).</param>
public record EntradaReglas(
    ModoZona Modo,
    PerfilZona Perfil,
    LecturaActual Lectura,
    IReadOnlyDictionary<TipoActuador, EstadoActuadorReglas> Actuadores,
    DateTime? UltimoFinRiegoUtc,
    DateTime AhoraUtc,
    TimeOnly HoraLocal,
    OpcionesReglas Opciones);

/// <summary>Una acción que el motor decide tomar, con la regla que la originó y el valor observado (RN-05).</summary>
public record DecisionRegla(TipoActuador Actuador, bool Encender, string Regla, double ValorObservado, string Motivo);

/// <summary>
/// Motor de reglas automáticas (RF-32 a RF-35, ESPECIFICACION_TECNICA.md §5.3). Clase pura:
/// recibe una EntradaReglas y devuelve las decisiones; no envía comandos ni consulta nada.
///
/// - Modo Manual: no decide nada (RN-11). Al volver a Automático, decide con la siguiente lectura (RN-12).
/// - Un actuador con un comando pendiente se deja quieto hasta que se confirme.
/// - Riego (RN-07): enciende si el suelo está bajo el mínimo y ya pasó la espera desde el último riego.
///   El apagado lo hace el SupervisorService al cumplirse la duración.
/// - Ventilación (RN-08): enciende sobre el máximo; apaga al bajar 2 °C del máximo (histéresis).
/// - Iluminación (RN-09): enciende de día (06:00-18:00) si la luz está bajo el mínimo; apaga fuera
///   de ese horario o cuando la luz llega al mínimo + 100 lx.
/// </summary>
public static class MotorReglas
{
    public static IReadOnlyList<DecisionRegla> Evaluar(EntradaReglas entrada)
    {
        if (entrada.Modo == ModoZona.Manual)
        {
            return [];
        }

        var decisiones = new List<DecisionRegla>();

        if (EstaLibre(entrada, TipoActuador.Riego, out var riego))
        {
            var decision = EvaluarRiego(entrada, riego);
            if (decision is not null) decisiones.Add(decision);
        }

        if (EstaLibre(entrada, TipoActuador.Ventilacion, out var ventilacion))
        {
            var decision = EvaluarVentilacion(entrada, ventilacion);
            if (decision is not null) decisiones.Add(decision);
        }

        if (EstaLibre(entrada, TipoActuador.Iluminacion, out var iluminacion))
        {
            var decision = EvaluarIluminacion(entrada, iluminacion);
            if (decision is not null) decisiones.Add(decision);
        }

        return decisiones;
    }

    // RN-07
    private static DecisionRegla? EvaluarRiego(EntradaReglas e, EstadoActuadorReglas riego)
    {
        var suelo = e.Lectura.HumedadSuelo;
        var minimo = e.Perfil.HumSueloMin;
        if (riego.Encendido || suelo >= minimo)
        {
            return null;
        }

        var espera = TimeSpan.FromMinutes(e.Perfil.EsperaRiegoMin);
        var esperaCumplida = e.UltimoFinRiegoUtc is null || e.AhoraUtc - e.UltimoFinRiegoUtc.Value >= espera;
        if (!esperaCumplida)
        {
            return null;
        }

        return new DecisionRegla(TipoActuador.Riego, true, "RN-07", suelo,
            $"Humedad del suelo {N(suelo)} % < mínimo {N(minimo)} % (RN-07)");
    }

    // RN-08
    private static DecisionRegla? EvaluarVentilacion(EntradaReglas e, EstadoActuadorReglas ventilacion)
    {
        var temperatura = e.Lectura.Temperatura;
        var maximo = e.Perfil.TempMax;

        if (!ventilacion.Encendido && temperatura > maximo)
        {
            return new DecisionRegla(TipoActuador.Ventilacion, true, "RN-08", temperatura,
                $"Temperatura {N(temperatura)} °C > máximo {N(maximo)} °C (RN-08)");
        }

        var limiteApagado = maximo - e.Opciones.HisteresisVentilacionC;
        if (ventilacion.Encendido && temperatura <= limiteApagado)
        {
            return new DecisionRegla(TipoActuador.Ventilacion, false, "RN-08", temperatura,
                $"Temperatura {N(temperatura)} °C ≤ {N(limiteApagado)} °C (máximo {N(maximo)} − {N(e.Opciones.HisteresisVentilacionC)}) (RN-08)");
        }

        return null;
    }

    // RN-09
    private static DecisionRegla? EvaluarIluminacion(EntradaReglas e, EstadoActuadorReglas iluminacion)
    {
        var luz = e.Lectura.Luz;
        var minimo = e.Perfil.LuzMin;
        var inicio = e.Opciones.HoraInicioLuz;
        var fin = e.Opciones.HoraFinLuz;
        var dentroFranja = e.HoraLocal >= inicio && e.HoraLocal < fin;

        if (!iluminacion.Encendido && dentroFranja && luz < minimo)
        {
            return new DecisionRegla(TipoActuador.Iluminacion, true, "RN-09", luz,
                $"Luz {N(luz)} lx < mínimo {N(minimo)} lx en horario de luz (RN-09)");
        }

        if (iluminacion.Encendido && !dentroFranja)
        {
            return new DecisionRegla(TipoActuador.Iluminacion, false, "RN-09", luz,
                $"Fuera del horario de luz {inicio:HH\\:mm}–{fin:HH\\:mm} (RN-09)");
        }

        var limiteApagado = minimo + e.Opciones.MargenLuzLx;
        if (iluminacion.Encendido && luz >= limiteApagado)
        {
            return new DecisionRegla(TipoActuador.Iluminacion, false, "RN-09", luz,
                $"Luz {N(luz)} lx ≥ {N(limiteApagado)} lx (mínimo + {N(e.Opciones.MargenLuzLx)}) (RN-09)");
        }

        return null;
    }

    /// <summary>True si el actuador existe y no tiene un comando pendiente.</summary>
    private static bool EstaLibre(EntradaReglas e, TipoActuador tipo, out EstadoActuadorReglas estado)
    {
        if (e.Actuadores.TryGetValue(tipo, out var encontrado) && !encontrado.Pendiente)
        {
            estado = encontrado;
            return true;
        }
        estado = new EstadoActuadorReglas(false, true);
        return false;
    }

    /// <summary>Número corto para los motivos: 28, 28.5 o 1,200.</summary>
    private static string N(double valor) => valor.ToString("#,0.#", CultureInfo.InvariantCulture);
}
