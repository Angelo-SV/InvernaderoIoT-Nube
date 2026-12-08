using Invernadero.Web.Datos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;

namespace Invernadero.Tests;

/// <summary>
/// Versión publicada (CLAUDE.md §11): la BD puede estar en una carpeta que todavía no existe
/// (en Azure: /home/data) y, con Invernadero:UsarWal = false, queda en modo DELETE.
/// </summary>
public class InicializadorBaseDatosTests : IDisposable
{
    private readonly string _carpetaRaiz = Path.Combine(Path.GetTempPath(), $"invernadero-carpeta-{Guid.NewGuid():N}");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_carpetaRaiz))
        {
            Directory.Delete(_carpetaRaiz, recursive: true);
        }
    }

    [Fact]
    public void CreaLaCarpetaDeLaBaseDatos()
    {
        var archivo = Path.Combine(_carpetaRaiz, "data", "invernadero.db");

        InicializadorBaseDatos.CrearCarpetaDeLaBaseDatos($"Data Source={archivo}");

        Assert.True(Directory.Exists(Path.Combine(_carpetaRaiz, "data")));
    }

    [Theory]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=invernadero.db")]
    public void NoFallaConBdEnMemoriaNiRutaRelativa(string cadena)
    {
        InicializadorBaseDatos.CrearCarpetaDeLaBaseDatos(cadena);
    }

    [Fact]
    public async Task ConWalApagadoLaBdQuedaEnModoDelete_EnCarpetaNueva()
    {
        var archivo = Path.Combine(_carpetaRaiz, "data", "invernadero.db");

        using (var fabrica = new FabricaWebPruebas().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Invernadero", $"Data Source={archivo}");
            b.UseSetting("Invernadero:UsarWal", "false");
        }))
        {
            using var cliente = fabrica.CreateClient(); // arranca la app: migra y siembra
            var respuesta = await cliente.GetAsync("/Login");
            respuesta.EnsureSuccessStatusCode();
        }

        Assert.True(File.Exists(archivo));
        using var conexion = new SqliteConnection($"Data Source={archivo}");
        await conexion.OpenAsync();
        using var comando = conexion.CreateCommand();
        comando.CommandText = "PRAGMA journal_mode;";
        Assert.Equal("delete", (string?)await comando.ExecuteScalarAsync());
    }
}
