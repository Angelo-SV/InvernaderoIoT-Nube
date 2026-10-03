using System.Diagnostics;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Base de datos SQLite en un archivo temporal (como en producción) con el volumen real de lecturas.
/// Se crea una sola vez y la comparten todas las pruebas de <see cref="RendimientoTests"/>:
/// - Zonas 1 y 3: 1 día de lecturas cada 5 s (17 280 cada una).
/// - Zona 2: 7 días (120 960).
/// Total ≈ 155 000 filas.
/// </summary>
public sealed class DatosRendimiento : IAsyncLifetime
{
    public static readonly DateTimeOffset Ahora = new(2026, 10, 10, 18, 0, 0, TimeSpan.Zero); // 12:00 hora CR
    public static readonly DateOnly Hoy = new(2026, 10, 10);
    public const int LecturasPorDia = 17_280; // 24 h × 60 min × 12 lecturas por minuto

    private readonly string _archivo = Path.Combine(Path.GetTempPath(), $"invernadero-rendimiento-{Guid.NewGuid():N}.db");

    public FakeTimeProvider Reloj { get; } = new(Ahora);
    public DbContextOptions<InvernaderoDbContext> Opciones { get; private set; } = null!;
    public int Zona1 { get; private set; }
    public int Zona2 { get; private set; }
    public int Zona3 { get; private set; }

    public async Task InitializeAsync()
    {
        Opciones = new DbContextOptionsBuilder<InvernaderoDbContext>()
            .UseSqlite($"Data Source={_archivo};Pooling=False").Options;
        await using (var db = new InvernaderoDbContext(Opciones))
        {
            await db.Database.MigrateAsync();
            await DatosIniciales.SembrarAsync(db, Reloj);
            Zona1 = (await db.Zonas.SingleAsync(z => z.DispositivoId == "esp32-zona1")).Id;
            Zona2 = (await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona2")).Id;
            Zona3 = (await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona3")).Id;
        }

        await InsertarLecturasAsync([(Zona1, "esp32-zona1", 1), (Zona2, "sim-zona2", 7), (Zona3, "sim-zona3", 1)]);
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_archivo);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Carga masiva para preparar la prueba. Se usa ADO.NET con parámetros dentro de una transacción
    /// porque insertar 155 000 filas con EF tardaría demasiado. Es solo código de prueba.
    /// </summary>
    private async Task InsertarLecturasAsync((int ZonaId, string Dispositivo, int Dias)[] zonas)
    {
        await using var conexion = new SqliteConnection($"Data Source={_archivo};Pooling=False");
        await conexion.OpenAsync();
        await using var transaccion = conexion.BeginTransaction();
        var comando = conexion.CreateCommand();
        comando.Transaction = transaccion;
        comando.CommandText =
            "INSERT INTO Lecturas (ZonaId, DispositivoId, FechaUtc, Temperatura, HumedadAire, HumedadSuelo, Luz) " +
            "VALUES ($zona, $dispositivo, $fecha, $temp, 70, 60, 800)";
        var zona = comando.Parameters.Add("$zona", SqliteType.Integer);
        var dispositivo = comando.Parameters.Add("$dispositivo", SqliteType.Text);
        var fecha = comando.Parameters.Add("$fecha", SqliteType.Text);
        var temp = comando.Parameters.Add("$temp", SqliteType.Real);

        var fin = Ahora.UtcDateTime;
        foreach (var z in zonas)
        {
            zona.Value = z.ZonaId;
            dispositivo.Value = z.Dispositivo;
            var i = 0;
            for (var t = fin.AddDays(-z.Dias); t < fin; t = t.AddSeconds(5), i++)
            {
                fecha.Value = t.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF"); // mismo formato que guarda EF Core
                temp.Value = 20 + (i % 100) / 10.0;
                comando.ExecuteNonQuery(); // sincrónico: en SQLite es más rápido para miles de filas
            }
        }
        await transaccion.CommitAsync();
    }
}

/// <summary>
/// RNF-08: con el volumen real de datos (3 zonas, una lectura cada 5 s) las consultas de gráficas
/// y reportes siguen respondiendo rápido gracias al índice (ZonaId, FechaUtc) y a la agregación.
/// Para omitir estas pruebas: dotnet test --filter "Categoria!=Rendimiento".
/// </summary>
[Trait("Categoria", "Rendimiento")]
public class RendimientoTests(DatosRendimiento datos) : IClassFixture<DatosRendimiento>
{
    /// <summary>Tiempo máximo por consulta. Holgado para equipos lentos; en la práctica tarda mucho menos.</summary>
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(2);
    private static readonly DateOnly Hoy = DatosRendimiento.Hoy;
    private const int LecturasPorDia = DatosRendimiento.LecturasPorDia;

    private InvernaderoDbContext NuevoContexto() => new(datos.Opciones);

    private ServicioReportes NuevoServicioReportes(InvernaderoDbContext db) =>
        new(db, new HoraCostaRica(Options.Create(new OpcionesInvernadero())), datos.Reloj);

    /// <summary>Ejecuta la consulta, mide cuánto tarda y falla si supera el límite.</summary>
    private static async Task<T> MedirAsync<T>(Func<Task<T>> consulta)
    {
        var cronometro = Stopwatch.StartNew();
        var resultado = await consulta();
        cronometro.Stop();
        Assert.True(cronometro.Elapsed < Limite,
            $"La consulta tardó {cronometro.ElapsedMilliseconds} ms (límite {Limite.TotalMilliseconds} ms).");
        return resultado;
    }

    [Fact]
    public async Task SeCargoElVolumenEsperado()
    {
        await using var db = NuevoContexto();
        Assert.Equal(LecturasPorDia * 9, await db.Lecturas.CountAsync());
    }

    [Fact]
    public async Task GraficasDelDetalle_24Horas_SonRapidasYAgregadas_RNF08()
    {
        await using var db = NuevoContexto();
        var servicio = new ServicioHistorial(db, datos.Reloj);

        foreach (var zona in new[] { datos.Zona1, datos.Zona2, datos.Zona3 })
        {
            var puntos = await MedirAsync(() => servicio.Ultimas24HorasAsync(zona));
            // 17 280 lecturas se convierten en unos 288 puntos de 5 minutos.
            Assert.InRange(puntos.Count, 288, 289);
        }
    }

    [Fact]
    public async Task HistorialDeReportes_1Dia_Y_7Dias_EsRapido_RNF08()
    {
        await using var db = NuevoContexto();
        var servicio = NuevoServicioReportes(db);

        var unDia = await MedirAsync(() => servicio.HistorialAsync(datos.Zona1, Variable.Temperatura, Hoy.AddDays(-1), Hoy));
        Assert.True(unDia!.HayDatos);

        var sieteDias = await MedirAsync(() => servicio.HistorialAsync(datos.Zona2, Variable.Temperatura, Hoy.AddDays(-7), Hoy));
        Assert.Equal(TimeSpan.FromHours(1), sieteDias!.Cubeta); // más de 2 días → cubetas de 1 hora
        Assert.True(sieteDias.HayDatos);
    }

    [Fact]
    public async Task ResumenDe7Dias_EsRapido_RNF08()
    {
        await using var db = NuevoContexto();
        var servicio = NuevoServicioReportes(db);

        var filas = await MedirAsync(() => servicio.ResumenAsync(Hoy.AddDays(-7), Hoy));

        Assert.Equal(LecturasPorDia * 7, filas.Single(f => f.Zona.StartsWith("Zona 2")).Lecturas);
    }

    [Fact]
    public async Task CsvDe1Dia_EsRapido_RNF08()
    {
        await using var db = NuevoContexto();
        var servicio = NuevoServicioReportes(db);
        using var salida = new MemoryStream();

        await MedirAsync(async () =>
        {
            await servicio.EscribirCsvAsync(datos.Zona1, Hoy.AddDays(-1), Hoy, salida);
            return salida.Length;
        });

        Assert.True(salida.Length > 500_000); // unas 17 000 filas de texto
    }
}
