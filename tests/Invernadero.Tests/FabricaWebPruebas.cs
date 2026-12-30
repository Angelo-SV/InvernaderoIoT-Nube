using Invernadero.Web.Mqtt;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Invernadero.Tests;

/// <summary>
/// Levanta la aplicación web para pruebas de integración:
/// usa una base de datos SQLite temporal (se borra al terminar) y
/// no se conecta al broker MQTT, para no depender de internet.
/// </summary>
public class FabricaWebPruebas : WebApplicationFactory<Program>
{
    private readonly string _rutaBd = Path.Combine(Path.GetTempPath(), $"invernadero-pruebas-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Invernadero", $"Data Source={_rutaBd}");

        builder.ConfigureServices(servicios =>
        {
            var ingesta = servicios.Single(d =>
                d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(IngestaMqttService));
            servicios.Remove(ingesta);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // SQLite mantiene conexiones en un pool; se liberan antes de borrar los archivos.
        // Solo las de esta BD: otras clases de prueba corren en paralelo con las suyas.
        using (var conexion = new SqliteConnection($"Data Source={_rutaBd}"))
        {
            SqliteConnection.ClearPool(conexion);
        }
        foreach (var archivo in new[] { _rutaBd, _rutaBd + "-wal", _rutaBd + "-shm" })
        {
            if (File.Exists(archivo))
            {
                File.Delete(archivo);
            }
        }
    }
}
