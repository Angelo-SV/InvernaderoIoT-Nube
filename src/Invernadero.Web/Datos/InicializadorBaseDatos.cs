using Invernadero.Web.Configuracion;
using Invernadero.Web.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Invernadero.Web.Datos;

/// <summary>
/// Prepara la base de datos al arrancar la aplicación.
/// </summary>
public static class InicializadorBaseDatos
{
    public static async Task InicializarAsync(IServiceProvider servicios, CancellationToken ct = default)
    {
        using var scope = servicios.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        var reloj = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var opciones = scope.ServiceProvider.GetRequiredService<IOptions<OpcionesInvernadero>>().Value;

        // 0. Crea la carpeta del archivo de la BD si no existe (en Azure: /home/data).
        CrearCarpetaDeLaBaseDatos(db.Database.GetConnectionString());

        // 1. Crea o actualiza las tablas según las migraciones (no hace falta "dotnet ef database update").
        await db.Database.MigrateAsync(ct);

        // 2. Modo WAL: las escrituras de fondo y las lecturas de la UI no se bloquean entre sí.
        //    En Azure se apaga (Invernadero:UsarWal = false) porque la BD está en un disco de red.
        //    El modo queda guardado en el archivo, por eso se fija siempre de forma explícita.
        //    Son instrucciones constantes, sin datos del usuario (RNF-13, ver GuardiaSqlTests).
        if (opciones.UsarWal)
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=DELETE;", ct);
        }

        // 3. Datos de ejemplo si la BD está vacía.
        await DatosIniciales.SembrarAsync(db, reloj, ct);

        // 4. Carga en memoria el estado de las zonas activas.
        var cache = scope.ServiceProvider.GetRequiredService<EstadoZonasCache>();
        await cache.InicializarAsync(db, ct);
    }

    /// <summary>
    /// Lee la ruta del archivo en la cadena de conexión ("Data Source=...") y crea su carpeta.
    /// Las BD en memoria (":memory:") no tienen carpeta.
    /// </summary>
    public static void CrearCarpetaDeLaBaseDatos(string? cadenaConexion)
    {
        var archivo = new SqliteConnectionStringBuilder(cadenaConexion).DataSource;
        if (string.IsNullOrWhiteSpace(archivo) || archivo == ":memory:")
        {
            return;
        }

        var carpeta = Path.GetDirectoryName(Path.GetFullPath(archivo));
        if (!string.IsNullOrEmpty(carpeta))
        {
            Directory.CreateDirectory(carpeta); // no hace nada si ya existe
        }
    }
}
