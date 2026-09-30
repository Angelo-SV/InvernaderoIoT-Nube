// Simulador de las zonas 2 y 3 (M9, ESPECIFICACION_TECNICA.md §8).
// Publica lecturas cada IntervaloSegundos, responde a los comandos con su estado
// y permite forzar escenarios de prueba con el teclado.
using System.Text;
using Invernadero.Simulador;

Console.OutputEncoding = Encoding.UTF8;

var config = ConfiguracionSimulador.Cargar(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
var zonaHoraria = config.ObtenerZonaHoraria();

var dispositivos = config.Dispositivos.ToDictionary(
    d => d.DispositivoId,
    d => new DispositivoSimulado(d, Random.Shared));

if (dispositivos.Count == 0)
{
    Consola.Advertencia("No hay dispositivos en appsettings.json.");
    return;
}

using var cancelacion = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancelacion.Cancel();
};

Consola.Info("Simulador del invernadero");
Consola.Info($"Dispositivos: {string.Join(", ", dispositivos.Keys)} · Broker: {config.Mqtt.Host}:{config.Mqtt.Puerto} · Prefijo: {config.Mqtt.PrefijoTopics}");
Consola.Info("Teclas: [2]/[3] seleccionar · [C] calor extremo · [S] sequía · [D] desconectar/reconectar · " +
             "[F] fallo de confirmación · [N] normal · [Q] salir");

var conexion = new ConexionMqttSimulador(config, dispositivos);
var tareaConexion = conexion.MantenerConexionAsync(cancelacion.Token);

// ----- Teclado (en un hilo aparte, sin bloquear el ciclo principal) -----
var seleccionado = dispositivos.Values.First();
Consola.Info($"Seleccionado: {seleccionado.Id}");

var tareaTeclado = Task.Run(async () =>
{
    if (Console.IsInputRedirected)
    {
        return; // sin teclado disponible (por ejemplo, salida redirigida)
    }

    while (!cancelacion.IsCancellationRequested)
    {
        if (!Console.KeyAvailable)
        {
            await Task.Delay(100);
            continue;
        }

        var tecla = char.ToUpperInvariant(Console.ReadKey(intercept: true).KeyChar);
        var ahoraUtc = DateTime.UtcNow;

        switch (tecla)
        {
            case >= '0' and <= '9':
                // "2" selecciona sim-zona2, "3" selecciona sim-zona3, etc.
                var elegido = dispositivos.Values.FirstOrDefault(d => d.Id.EndsWith(tecla));
                if (elegido is not null)
                {
                    seleccionado = elegido;
                    Consola.Info($"Seleccionado: {seleccionado.Id}");
                }
                break;
            case 'C':
                seleccionado.IniciarCalorExtremo(ahoraUtc);
                Consola.Info($"{seleccionado.Id}: CALOR EXTREMO (+12 °C durante 2 minutos).");
                break;
            case 'S':
                seleccionado.IniciarSequia();
                Consola.Info($"{seleccionado.Id}: SEQUÍA (el suelo baja 3 puntos por tick hasta 15 %).");
                break;
            case 'D':
                var desconectado = seleccionado.AlternarDesconexion();
                Consola.Info($"{seleccionado.Id}: {(desconectado ? "DESCONECTADO (deja de publicar)" : "RECONECTADO")}.");
                break;
            case 'F':
                seleccionado.IniciarFalloConfirmacion();
                Consola.Info($"{seleccionado.Id}: FALLO DE CONFIRMACIÓN (ignora los comandos).");
                break;
            case 'N':
                seleccionado.VolverANormal();
                Consola.Info($"{seleccionado.Id}: vuelve a NORMAL.");
                break;
            case 'Q':
                cancelacion.Cancel();
                break;
        }
    }
});

// ----- Ciclo principal: una lectura por dispositivo en cada tick -----
using var temporizador = new PeriodicTimer(TimeSpan.FromSeconds(config.IntervaloSegundos));
var ultimoEstadoPeriodicoUtc = DateTime.UtcNow;

try
{
    do
    {
        var ahoraUtc = DateTime.UtcNow;
        var horaLocal = TimeZoneInfo.ConvertTimeFromUtc(ahoraUtc, zonaHoraria);
        var horaDecimal = horaLocal.TimeOfDay.TotalHours;

        foreach (var dispositivo in dispositivos.Values)
        {
            var lectura = dispositivo.Medir(ahoraUtc, horaDecimal);
            var estado = dispositivo.Estado(null);
            var publicado = !dispositivo.Desconectado && conexion.Conectado;

            if (publicado)
            {
                await conexion.PublicarLecturaAsync(dispositivo, lectura, cancelacion.Token);
            }

            Consola.Linea(
                $"[{horaLocal:HH:mm:ss}] {dispositivo.Id,-10} " +
                $"T={lectura.Temperatura,5:0.0} HA={lectura.HumedadAire,5:0.0} HS={lectura.HumedadSuelo,5:0.0} L={lectura.Luz,6:0} | " +
                $"Riego:{OnOff(estado.Riego)} Vent:{OnOff(estado.Ventilacion)} Luz:{OnOff(estado.Iluminacion)} | " +
                $"{dispositivo.DescribirEscenario()}{(publicado ? "" : " (no publicado)")}");
        }

        // Estado periódico cada 30 s, aunque no haya comandos.
        if ((ahoraUtc - ultimoEstadoPeriodicoUtc).TotalSeconds >= config.SegundosEstadoPeriodico)
        {
            ultimoEstadoPeriodicoUtc = ahoraUtc;
            foreach (var dispositivo in dispositivos.Values)
            {
                await conexion.PublicarEstadoAsync(dispositivo, null, cancelacion.Token);
            }
        }
    }
    while (await temporizador.WaitForNextTickAsync(cancelacion.Token));
}
catch (OperationCanceledException)
{
    // Se presionó Q o Ctrl+C.
}

cancelacion.Cancel();
await tareaConexion;
await tareaTeclado;
Consola.Info("Simulador detenido.");

static string OnOff(bool encendido) => encendido ? "on " : "off";
