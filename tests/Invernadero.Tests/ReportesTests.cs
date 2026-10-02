using System.Text;
using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Reportes con BD SQLite en memoria (RF-43, RF-44, RF-45, HU-19, HU-20, HU-23, spec §10).
/// "Ahora" es el 5 de octubre a las 12:00 hora de Costa Rica (18:00 UTC).
/// Los datos de prueba están el 4 de octubre (hora CR = UTC − 6).
/// </summary>
public class ReportesTests : IAsyncLifetime
{
    private static readonly DateOnly Dia4 = new(2026, 10, 4);
    private static readonly DateOnly Dia5 = new(2026, 10, 5);

    private readonly BaseDatosEnMemoria _bd = new();
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 10, 5, 18, 0, 0, TimeSpan.Zero));
    private InvernaderoDbContext _db = null!;
    private ServicioReportes _servicio = null!;
    private int _zona2;

    /// <summary>Fecha UTC de una hora local de Costa Rica del 4 de octubre.</summary>
    private static DateTime Local4(int hora, int minuto = 0) => new DateTime(2026, 10, 4, hora, minuto, 0, DateTimeKind.Utc).AddHours(6);

    public async Task InitializeAsync()
    {
        _db = _bd.CrearContexto();
        await DatosIniciales.SembrarAsync(_db, _reloj);
        _zona2 = (await _db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona2")).Id;
        _servicio = new ServicioReportes(_db, new HoraCostaRica(Options.Create(new OpcionesInvernadero())), _reloj);

        // Lecturas del 4 de octubre: temperaturas 20, 22.5 y 24 (promedio 22.2).
        foreach (var (hora, temp) in new[] { (10, 20.0), (10, 22.5), (11, 24.0) })
        {
            _db.Lecturas.Add(new Lectura
            {
                ZonaId = _zona2, DispositivoId = "sim-zona2", FechaUtc = Local4(hora, temp == 22.5 ? 1 : 0),
                Temperatura = temp, HumedadAire = 70, HumedadSuelo = 60, Luz = 800
            });
        }

        // Un riego de 30 minutos ese día y otro fuera del periodo.
        _db.PeriodosRiego.Add(new PeriodoRiego { ZonaId = _zona2, InicioUtc = Local4(10), FinUtc = Local4(10, 30), Origen = OrigenAccion.Automatica });
        _db.PeriodosRiego.Add(new PeriodoRiego { ZonaId = _zona2, InicioUtc = Local4(10).AddDays(-3), FinUtc = Local4(10, 45).AddDays(-3), Origen = OrigenAccion.Manual });

        // Dos alertas ese día y una de otro día.
        foreach (var fecha in new[] { Local4(10), Local4(15), Local4(10).AddDays(-3) })
        {
            _db.Alertas.Add(new Alerta
            {
                ZonaId = _zona2, Tipo = TipoAlerta.FueraDeRango, Variable = Variable.Temperatura,
                Severidad = Severidad.Advertencia, Estado = EstadoAlerta.Activa, Mensaje = "Prueba", FechaCreacionUtc = fecha
            });
        }
        await _db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        _bd.Dispose();
    }

    // ---------------- Resumen (RF-44, RF-45, HU-20, HU-23) ----------------

    [Fact]
    public async Task Resumen_PromedioMinimoYMaximo_HU20()
    {
        var fila = (await _servicio.ResumenAsync(Dia4, Dia4)).Single(f => f.Zona == "Zona 2 · Lechuga");

        Assert.Equal(3, fila.Lecturas);
        Assert.Equal(22.2, fila.Temperatura.Promedio);
        Assert.Equal(20, fila.Temperatura.Minimo);
        Assert.Equal(24, fila.Temperatura.Maximo);
        Assert.Equal(60, fila.HumedadSuelo.Promedio);
    }

    [Fact]
    public async Task Resumen_MinutosDeRiegoYLitros_RF44_RF45()
    {
        var fila = (await _servicio.ResumenAsync(Dia4, Dia4)).Single(f => f.Zona == "Zona 2 · Lechuga");

        Assert.Equal(30, fila.MinutosRiego);          // el riego de 3 días antes no cuenta
        Assert.Equal(2.0, fila.CaudalLitrosPorMinuto);
        Assert.Equal(60, fila.Litros);                 // 30 min × 2 L/min
    }

    [Fact]
    public async Task Resumen_CuentaSoloLasAlertasDelPeriodo_HU20()
    {
        var fila = (await _servicio.ResumenAsync(Dia4, Dia4)).Single(f => f.Zona == "Zona 2 · Lechuga");

        Assert.Equal(2, fila.Alertas);
    }

    [Fact]
    public async Task Resumen_ZonaSinLecturas_TieneValoresVacios()
    {
        var filas = await _servicio.ResumenAsync(Dia4, Dia4);

        Assert.Equal(3, filas.Count);
        var zona1 = filas.Single(f => f.Zona == "Zona 1 · Tomate");
        Assert.Equal(0, zona1.Lecturas);
        Assert.Null(zona1.Temperatura.Promedio);
        Assert.Equal(0, zona1.Litros);
    }

    // ---------------- Historial (RF-43, HU-19) ----------------

    [Fact]
    public async Task Historial_HastaDosDias_UsaCubetasDe5Minutos()
    {
        var historial = await _servicio.HistorialAsync(_zona2, Variable.Temperatura, Dia4, Dia5);

        Assert.NotNull(historial);
        Assert.Equal(TimeSpan.FromMinutes(5), historial.Cubeta);
        Assert.True(historial.HayDatos);
        Assert.Contains(21.3, historial.Serie.Where(v => v is not null).Cast<double>()); // 10:00 y 10:01 → promedio (20 + 22.5) / 2 ≈ 21.3
        Assert.Equal(15, historial.MinimoPerfil); // Lechuga
        Assert.Equal(24, historial.MaximoPerfil);
        Assert.Equal("°C", historial.Unidad);
        Assert.Equal("04/10 00:00", historial.Etiquetas[0]); // en hora de Costa Rica
    }

    [Fact]
    public async Task Historial_MasDeDosDias_UsaCubetasDe1Hora()
    {
        var historial = await _servicio.HistorialAsync(_zona2, Variable.Temperatura, Dia4.AddDays(-3), Dia5);

        Assert.Equal(TimeSpan.FromHours(1), historial!.Cubeta);
    }

    [Fact]
    public async Task Historial_SinLecturasEnElRango_NoTieneDatos_HU19()
    {
        var historial = await _servicio.HistorialAsync(_zona2, Variable.Temperatura, Dia4.AddDays(-2), Dia4.AddDays(-2));

        Assert.False(historial!.HayDatos);
    }

    [Fact]
    public async Task Historial_ElFinNoPasaDeAhora()
    {
        // Hoy (día 5) hasta las 12:00 de Costa Rica: 144 cubetas de 5 minutos, no 288.
        var historial = await _servicio.HistorialAsync(_zona2, Variable.Luz, Dia5, Dia5);

        Assert.Equal(144, historial!.Etiquetas.Count);
    }

    [Theory]
    [InlineData(5, 4, "posterior")]
    [InlineData(1, 32, "31 días")]
    public void Rango_Invalido_DaUnMensaje(int diaDesde, int diaHasta, string textoEsperado)
    {
        var desde = new DateOnly(2026, 10, diaDesde);
        var hasta = new DateOnly(2026, 10, 1).AddDays(diaHasta - 1);

        Assert.Contains(textoEsperado, ServicioReportes.ValidarRango(desde, hasta));
    }

    [Fact]
    public void Rango_De31Dias_EsValido()
    {
        Assert.Null(ServicioReportes.ValidarRango(new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)));
    }

    // ---------------- CSV (RF-43, nota N2) ----------------

    [Fact]
    public async Task Csv_TieneBomEncabezadoHoraLocalYPuntoDecimal()
    {
        using var salida = new MemoryStream();

        await _servicio.EscribirCsvAsync(_zona2, Dia4, Dia4, salida);

        var bytes = salida.ToArray();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]); // BOM: Excel lee bien las tildes
        var lineas = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("FechaHoraCostaRica,Zona,Temperatura,HumedadAire,HumedadSuelo,Luz", lineas[0]);
        Assert.Equal(4, lineas.Length); // encabezado + 3 lecturas
        Assert.Equal("2026-10-04 10:00:00,\"Zona 2 · Lechuga\",20,70,60,800", lineas[1]);
        Assert.Equal("2026-10-04 10:01:00,\"Zona 2 · Lechuga\",22.5,70,60,800", lineas[2]);
    }
}
