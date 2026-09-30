using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Invernadero.Tests;

/// <summary>
/// Levanta la aplicación web para pruebas de integración:
/// usa una base de datos SQLite temporal (se borra al terminar).
/// </summary>
public class FabricaWebPruebas : WebApplicationFactory<Program>
{
    private readonly string _rutaBd = Path.Combine(Path.GetTempPath(), $"invernadero-pruebas-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Invernadero", $"Data Source={_rutaBd}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // SQLite mantiene conexiones en un pool; se liberan antes de borrar los archivos.
        SqliteConnection.ClearAllPools();
        foreach (var archivo in new[] { _rutaBd, _rutaBd + "-wal", _rutaBd + "-shm" })
        {
            if (File.Exists(archivo))
            {
                File.Delete(archivo);
            }
        }
    }
}
