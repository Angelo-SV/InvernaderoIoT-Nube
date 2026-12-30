using Invernadero.Compartido.Mqtt;

namespace Invernadero.Simulacion;

/// <summary>Lo que pasó con un dispositivo en un ciclo, para mostrarlo en la consola.</summary>
public record ResultadoCiclo(DispositivoSimulado Dispositivo, LecturaMensaje Lectura, DateTime HoraLocal, bool Publicado);

/// <summary>
/// Ciclo de la simulación (M9, ESPECIFICACION_TECNICA.md §8): cada IntervaloSegundos publica una lectura
/// por dispositivo y cada SegundosEstadoPeriodico el estado de sus actuadores.
/// Lo usan la consola (Zonas 2 y 3) y el modo demo de la web (las 3 zonas).
/// </summary>
public class MotorSimulacion
{
    private readonly ConfiguracionSimulador _config;
    private readonly TimeZoneInfo _zonaHoraria;
    private readonly TimeProvider _reloj;
    private readonly ConexionMqttSimulador _conexion;

    /// <param name="info">Dónde escribir los mensajes informativos (consola o ILogger).</param>
    /// <param name="advertencia">Dónde escribir las advertencias.</param>
    public MotorSimulacion(ConfiguracionSimulador config, TimeProvider reloj, Action<string> info, Action<string> advertencia)
    {
        _config = config;
        _reloj = reloj;
        _zonaHoraria = config.ObtenerZonaHoraria();
        Dispositivos = config.Dispositivos.ToDictionary(d => d.DispositivoId, d => new DispositivoSimulado(d, Random.Shared));
        _conexion = new ConexionMqttSimulador(config, Dispositivos, info, advertencia);
    }

    public IReadOnlyDictionary<string, DispositivoSimulado> Dispositivos { get; }

    /// <summary>Simula hasta que se cancele. Al terminar cierra la conexión con el broker.</summary>
    public async Task EjecutarAsync(Action<ResultadoCiclo>? alMedir, CancellationToken ct)
    {
        // Si el ciclo falla, también se detiene la conexión: así quien llama se entera del error.
        using var detener = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tareaConexion = _conexion.MantenerConexionAsync(detener.Token);
        try
        {
            await PublicarPeriodicamenteAsync(alMedir, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Se pidió detener la simulación.
        }
        finally
        {
            await detener.CancelAsync();
            await tareaConexion;
        }
    }

    private async Task PublicarPeriodicamenteAsync(Action<ResultadoCiclo>? alMedir, CancellationToken ct)
    {
        using var temporizador = new PeriodicTimer(TimeSpan.FromSeconds(_config.IntervaloSegundos), _reloj);
        var ultimoEstadoUtc = _reloj.GetUtcNow().UtcDateTime;

        do
        {
            var ahoraUtc = _reloj.GetUtcNow().UtcDateTime;
            var horaLocal = TimeZoneInfo.ConvertTimeFromUtc(ahoraUtc, _zonaHoraria);

            foreach (var dispositivo in Dispositivos.Values)
            {
                var lectura = dispositivo.Medir(ahoraUtc, horaLocal.TimeOfDay.TotalHours);
                var publicado = !dispositivo.Desconectado && _conexion.Conectado;
                if (publicado)
                {
                    await _conexion.PublicarLecturaAsync(dispositivo, lectura, ct);
                }
                alMedir?.Invoke(new ResultadoCiclo(dispositivo, lectura, horaLocal, publicado));
            }

            // Estado periódico aunque no haya comandos.
            if ((ahoraUtc - ultimoEstadoUtc).TotalSeconds >= _config.SegundosEstadoPeriodico)
            {
                ultimoEstadoUtc = ahoraUtc;
                foreach (var dispositivo in Dispositivos.Values)
                {
                    await _conexion.PublicarEstadoAsync(dispositivo, null, ct);
                }
            }
        }
        while (await temporizador.WaitForNextTickAsync(ct));
    }
}
