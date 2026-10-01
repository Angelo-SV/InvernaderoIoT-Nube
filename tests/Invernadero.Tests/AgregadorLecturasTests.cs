using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Promedios por cubeta para las gráficas (RF-23, RF-25, RNF-08).</summary>
public class AgregadorLecturasTests
{
    private static readonly DateTime Inicio = new(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan CincoMinutos = TimeSpan.FromMinutes(5);

    private static Lectura L(DateTime fecha, double temp, double luz = 500) => new()
    {
        ZonaId = 1, DispositivoId = "sim-zona2", FechaUtc = fecha,
        Temperatura = temp, HumedadAire = 70, HumedadSuelo = 50, Luz = luz
    };

    [Fact]
    public void VeinticuatroHorasEnCubetasDe5Minutos_Dan288Puntos_RF23()
    {
        var puntos = AgregadorLecturas.Agrupar([], Inicio, Inicio.AddHours(24), CincoMinutos);

        Assert.Equal(288, puntos.Count);
        Assert.Equal(Inicio, puntos[0].InicioUtc);
        Assert.Equal(Inicio.AddMinutes(5 * 287), puntos[^1].InicioUtc);
    }

    [Fact]
    public void CadaCubeta_TieneElPromedioDeSusLecturas()
    {
        var lecturas = new[]
        {
            L(Inicio.AddSeconds(0), 20, luz: 100),
            L(Inicio.AddSeconds(5), 22, luz: 200),
            L(Inicio.AddMinutes(5).AddSeconds(10), 30, luz: 301)
        };

        var puntos = AgregadorLecturas.Agrupar(lecturas, Inicio, Inicio.AddMinutes(15), CincoMinutos);

        Assert.Equal(3, puntos.Count);
        Assert.Equal(21, puntos[0].Temperatura);
        Assert.Equal(150, puntos[0].Luz);
        Assert.Equal(30, puntos[1].Temperatura);
        Assert.Equal(301, puntos[1].Luz);
    }

    [Fact]
    public void CubetaSinLecturas_QuedaVacia_ParaMostrarElHueco()
    {
        var lecturas = new[] { L(Inicio.AddMinutes(1), 20), L(Inicio.AddMinutes(11), 24) };

        var puntos = AgregadorLecturas.Agrupar(lecturas, Inicio, Inicio.AddMinutes(15), CincoMinutos);

        Assert.Equal(20, puntos[0].Temperatura);
        Assert.Null(puntos[1].Temperatura);
        Assert.Null(puntos[1].Luz);
        Assert.Equal(24, puntos[2].Temperatura);
    }

    [Fact]
    public void LecturaJustoEnElBorde_CaeEnLaCubetaSiguiente()
    {
        var lecturas = new[] { L(Inicio.AddMinutes(5), 25) }; // 12:05:00 exacto

        var puntos = AgregadorLecturas.Agrupar(lecturas, Inicio, Inicio.AddMinutes(10), CincoMinutos);

        Assert.Null(puntos[0].Temperatura);
        Assert.Equal(25, puntos[1].Temperatura);
    }

    [Fact]
    public void LecturasFueraDelPeriodo_SeIgnoran()
    {
        var lecturas = new[] { L(Inicio.AddMinutes(-1), 99), L(Inicio.AddMinutes(10), 99) };

        var puntos = AgregadorLecturas.Agrupar(lecturas, Inicio, Inicio.AddMinutes(10), CincoMinutos);

        Assert.All(puntos, p => Assert.Null(p.Temperatura));
    }

    [Fact]
    public void ElInicio_SeAlineaAlBordeDeLaCubeta()
    {
        Assert.Equal(Inicio.AddMinutes(5), AgregadorLecturas.AlinearHaciaAbajo(Inicio.AddMinutes(7).AddSeconds(30), CincoMinutos));
    }
}
