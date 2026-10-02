using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Minutos de riego y litros para los reportes (RF-44, RF-45, HU-23).</summary>
public class CalculadoraRiegoTests
{
    private static readonly DateTime Desde = new(2026, 10, 4, 6, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Hasta = new(2026, 10, 5, 6, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Ahora = new(2026, 10, 6, 0, 0, 0, DateTimeKind.Utc);

    private static PeriodoRiego P(DateTime inicio, DateTime? fin) => new() { ZonaId = 1, InicioUtc = inicio, FinUtc = fin };

    [Fact]
    public void PeriodoDentroDelRango_CuentaCompleto()
    {
        var periodos = new[] { P(Desde.AddHours(2), Desde.AddHours(2).AddMinutes(30)) };

        Assert.Equal(30, CalculadoraRiego.MinutosDeRiego(periodos, Desde, Hasta, Ahora));
    }

    [Fact]
    public void PeriodoQueCruzaLosBordes_SeRecorta()
    {
        var periodos = new[]
        {
            P(Desde.AddMinutes(-10), Desde.AddMinutes(5)),   // empezó antes: cuentan 5 min
            P(Hasta.AddMinutes(-3), Hasta.AddMinutes(20))     // termina después: cuentan 3 min
        };

        Assert.Equal(8, CalculadoraRiego.MinutosDeRiego(periodos, Desde, Hasta, Ahora));
    }

    [Fact]
    public void PeriodoAbierto_CuentaHastaAhora()
    {
        var ahora = Desde.AddHours(1);
        var periodos = new[] { P(Desde.AddMinutes(50), null) }; // riego todavía encendido

        Assert.Equal(10, CalculadoraRiego.MinutosDeRiego(periodos, Desde, Hasta, ahora));
    }

    [Fact]
    public void PeriodoFueraDelRango_NoCuenta()
    {
        var periodos = new[] { P(Desde.AddDays(-2), Desde.AddDays(-2).AddMinutes(30)), P(Hasta.AddHours(1), Hasta.AddHours(2)) };

        Assert.Equal(0, CalculadoraRiego.MinutosDeRiego(periodos, Desde, Hasta, Ahora));
    }

    [Fact]
    public void Litros_SonMinutosPorCaudal_RF45()
    {
        Assert.Equal(75, CalculadoraRiego.Litros(30, 2.5));
    }
}
