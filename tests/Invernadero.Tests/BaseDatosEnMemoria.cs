using Invernadero.Web.Datos;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Tests;

/// <summary>
/// Base de datos SQLite en memoria para pruebas. Vive mientras la conexión esté abierta,
/// así que se pueden crear varios DbContext sobre los mismos datos.
/// </summary>
public sealed class BaseDatosEnMemoria : IDisposable
{
    private readonly SqliteConnection _conexion;

    public BaseDatosEnMemoria()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();

        using var db = CrearContexto();
        db.Database.Migrate();
    }

    public DbContextOptions<InvernaderoDbContext> Opciones =>
        new DbContextOptionsBuilder<InvernaderoDbContext>().UseSqlite(_conexion).Options;

    public InvernaderoDbContext CrearContexto() => new(Opciones);

    public void Dispose() => _conexion.Dispose();
}
