using Invernadero.Compartido.Mqtt;
using Invernadero.Web.Mqtt;

namespace Invernadero.Tests;

/// <summary>
/// Reemplazo del publicador MQTT para las pruebas: no se conecta a ningún broker,
/// solo guarda los comandos "publicados". Con HayBroker = false simula que no hay conexión.
/// </summary>
public class PublicadorFalso : IPublicadorComandos
{
    public record Publicacion(string DispositivoId, ComandoMensaje Comando);

    public bool HayBroker { get; set; } = true;

    public List<Publicacion> Publicados { get; } = [];

    public Task<bool> PublicarComandoAsync(string dispositivoId, ComandoMensaje comando, CancellationToken ct = default)
    {
        if (!HayBroker)
        {
            return Task.FromResult(false);
        }

        lock (Publicados)
        {
            Publicados.Add(new Publicacion(dispositivoId, comando));
        }
        return Task.FromResult(true);
    }
}
