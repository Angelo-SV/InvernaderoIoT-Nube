using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;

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

        // 1. Crea o actualiza las tablas según las migraciones (no hace falta "dotnet ef database update").
        await db.Database.MigrateAsync(ct);

        // 2. Modo WAL: las escrituras de fondo y las lecturas de la UI no se bloquean entre sí.
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);

        // 3. Datos de ejemplo si la BD está vacía.
        await DatosIniciales.SembrarAsync(db, reloj, ct);

        // 4. Carga en memoria el estado de las zonas activas.
        var cache = scope.ServiceProvider.GetRequiredService<EstadoZonasCache>();
        await cache.InicializarAsync(db, ct);
    }
}
