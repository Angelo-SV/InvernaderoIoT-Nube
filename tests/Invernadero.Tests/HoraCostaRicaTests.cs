using Invernadero.Web.Configuracion;
using Invernadero.Web.Servicios;
using Microsoft.Extensions.Options;

namespace Invernadero.Tests;

/// <summary>
/// RNF-19: las fechas se muestran en hora de Costa Rica (UTC-6, sin horario de verano).
/// En Azure (Linux) la zona se encuentra con el nombre IANA "America/Costa_Rica"; aquí se fuerza
/// ese nombre (el respaldo de Windows se deja inválido) para comprobar que ese camino funciona.
/// </summary>
public class HoraCostaRicaTests
{
    private static HoraCostaRica SoloConNombreIana() => new(Options.Create(new OpcionesInvernadero
    {
        ZonaHoraria = "America/Costa_Rica",
        ZonaHorariaWindows = "Zona-Que-No-Existe"
    }));

    [Fact]
    public void EncuentraLaZonaPorSuNombreIana()
    {
        Assert.Equal("America/Costa_Rica", SoloConNombreIana().IdZona);
    }

    [Theory]
    [InlineData(1, 15)]   // enero
    [InlineData(7, 15)]   // julio: Costa Rica no cambia de hora en el año
    public void ConvierteUtcAHoraLocalMenos6(int mes, int dia)
    {
        var hora = SoloConNombreIana();
        var utc = new DateTime(2026, mes, dia, 18, 0, 0, DateTimeKind.Utc);

        Assert.Equal(new DateTime(2026, mes, dia, 12, 0, 0), hora.DesdeUtc(utc));
        Assert.Equal(new DateTime(2026, 12, 7, 6, 0, 0, DateTimeKind.Utc), hora.InicioDelDiaEnUtc(new DateOnly(2026, 12, 7)));
    }
}
