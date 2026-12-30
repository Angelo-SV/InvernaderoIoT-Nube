using Invernadero.Compartido.Mqtt;

namespace Invernadero.Simulacion;

/// <summary>
/// Un dispositivo simulado (una zona). Calcula sus lecturas en cada tick según
/// ESPECIFICACION_TECNICA.md §8, aplica los comandos y mantiene los escenarios de prueba.
/// Se usa desde dos hilos (el ciclo principal y la recepción MQTT), por eso todo pasa por un candado.
/// </summary>
public class DispositivoSimulado
{
    private const double TemperaturaMin = -10, TemperaturaMax = 60;
    private const double DuracionCalorMinutos = 2;
    private const double SubidaCalorC = 12;
    private const double EnfriamientoMaximoC = 6;
    private const double PasoEnfriamientoC = 0.3;
    private const double LuzNocturna = 20;
    private const double MinimoSequia = 15;

    private readonly ConfiguracionDispositivo _config;
    private readonly Random _azar;
    private readonly object _candado = new();

    private double _humedadSuelo;
    private double _enfriamiento;          // grados que la ventilación ha bajado la temperatura (0 a -6)
    private bool _riego, _ventilacion, _iluminacion;
    private DateTime? _calorHastaUtc;
    private bool _sequia, _desconectado, _ignorarComandos;

    public DispositivoSimulado(ConfiguracionDispositivo config, Random azar)
    {
        _config = config;
        _azar = azar;
        _humedadSuelo = config.HumSueloInicial;
    }

    public string Id => _config.DispositivoId;

    /// <summary>Escenario D: si está "desconectado" no publica nada.</summary>
    public bool Desconectado
    {
        get { lock (_candado) { return _desconectado; } }
    }

    /// <summary>Escenario F: ignora los comandos (no responde con estado).</summary>
    public bool IgnoraComandos
    {
        get { lock (_candado) { return _ignorarComandos; } }
    }

    /// <summary>Calcula la lectura de este tick.</summary>
    /// <param name="ahoraUtc">Hora actual en UTC (para el escenario de calor).</param>
    /// <param name="horaLocal">Hora del día en Costa Rica, en horas decimales (14.5 = 14:30).</param>
    public LecturaMensaje Medir(DateTime ahoraUtc, double horaLocal)
    {
        lock (_candado)
        {
            // Temperatura: ciclo diario con pico a las 14:00 (sin(…) = 1 cuando horaLocal = 14).
            var tendencia = _config.TempBase + 5 * Math.Sin(2 * Math.PI * (horaLocal - 8) / 24);

            // La ventilación enfría 0.3 °C por tick hasta −6 °C; al apagarse se recupera al mismo ritmo.
            _enfriamiento = _ventilacion
                ? Math.Max(_enfriamiento - PasoEnfriamientoC, -EnfriamientoMaximoC)
                : Math.Min(_enfriamiento + PasoEnfriamientoC, 0);

            if (_calorHastaUtc is not null && ahoraUtc >= _calorHastaUtc)
            {
                _calorHastaUtc = null; // terminó el calor extremo
            }
            var calor = _calorHastaUtc is null ? 0 : SubidaCalorC;

            var temperatura = Math.Clamp(tendencia + _enfriamiento + calor + Ruido(0.3), TemperaturaMin, TemperaturaMax);

            // Humedad del aire: se mueve al revés que la temperatura.
            var humedadAire = Math.Clamp(_config.HumAireBase - 1.5 * (temperatura - _config.TempBase) + Ruido(1), 0, 100);

            // Humedad del suelo: se seca poco a poco (más rápido con calor o sequía) y sube con el riego.
            var secado = _sequia ? 3 : temperatura > 28 ? 0.3 : 0.15;
            var nuevaHumedadSuelo = _humedadSuelo - secado + (_riego ? 1.5 : 0);
            if (_sequia && nuevaHumedadSuelo < MinimoSequia)
            {
                nuevaHumedadSuelo = Math.Min(_humedadSuelo, MinimoSequia); // la sequía baja hasta 15 %
            }
            _humedadSuelo = Math.Clamp(nuevaHumedadSuelo, 0, 100);

            // Luz natural: curva de día entre 06:00 y 18:00. La lámpara de crecimiento NO cambia la lectura,
            // porque el sensor mide luz natural (así la regla RN-09 no enciende y apaga sin parar).
            var luz = horaLocal is >= 6 and < 18
                ? LuzNocturna + (_config.LuzPico - LuzNocturna) * Math.Sin(Math.PI * (horaLocal - 6) / 12)
                : LuzNocturna;
            luz = Math.Max(0, luz * (1 + Ruido(0.05)));

            return new LecturaMensaje
            {
                DispositivoId = Id,
                Temperatura = Math.Round(temperatura, 1),
                HumedadAire = Math.Round(humedadAire, 1),
                HumedadSuelo = Math.Round(_humedadSuelo, 1),
                Luz = Math.Round(luz)
            };
        }
    }

    /// <summary>Aplica un comando recibido. Devuelve false si el comando no es válido.</summary>
    public bool AplicarComando(ComandoMensaje comando)
    {
        bool encender;
        switch (comando.Accion)
        {
            case ValoresComando.Encender: encender = true; break;
            case ValoresComando.Apagar: encender = false; break;
            default: return false;
        }

        lock (_candado)
        {
            switch (comando.Actuador)
            {
                case ValoresComando.Riego: _riego = encender; break;
                case ValoresComando.Ventilacion: _ventilacion = encender; break;
                case ValoresComando.Iluminacion: _iluminacion = encender; break;
                default: return false;
            }
        }
        return true;
    }

    /// <summary>Mensaje de estado de los actuadores (con el comando al que responde, o null).</summary>
    public EstadoMensaje Estado(string? comandoId)
    {
        lock (_candado)
        {
            return new EstadoMensaje
            {
                DispositivoId = Id,
                ComandoId = comandoId,
                Riego = _riego,
                Ventilacion = _ventilacion,
                Iluminacion = _iluminacion
            };
        }
    }

    // ----- Escenarios de prueba (teclado) -----

    public void IniciarCalorExtremo(DateTime ahoraUtc)
    {
        lock (_candado) { _calorHastaUtc = ahoraUtc.AddMinutes(DuracionCalorMinutos); }
    }

    public void IniciarSequia()
    {
        lock (_candado) { _sequia = true; }
    }

    /// <summary>Cambia entre desconectado y conectado. Devuelve el nuevo valor.</summary>
    public bool AlternarDesconexion()
    {
        lock (_candado) { return _desconectado = !_desconectado; }
    }

    public void IniciarFalloConfirmacion()
    {
        lock (_candado) { _ignorarComandos = true; }
    }

    public void VolverANormal()
    {
        lock (_candado)
        {
            _calorHastaUtc = null;
            _sequia = false;
            _desconectado = false;
            _ignorarComandos = false;
        }
    }

    public string DescribirEscenario()
    {
        lock (_candado)
        {
            var activos = new List<string>();
            if (_calorHastaUtc is not null) activos.Add("Calor extremo");
            if (_sequia) activos.Add("Sequía");
            if (_desconectado) activos.Add("Desconectado");
            if (_ignorarComandos) activos.Add("Ignora comandos");
            return activos.Count == 0 ? "Normal" : string.Join(" + ", activos);
        }
    }

    /// <summary>Número aleatorio entre −amplitud y +amplitud.</summary>
    private double Ruido(double amplitud) => (_azar.NextDouble() * 2 - 1) * amplitud;
}
