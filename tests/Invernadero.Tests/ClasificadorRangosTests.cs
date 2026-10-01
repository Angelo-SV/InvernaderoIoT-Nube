using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Resaltado de valores fuera del rango del perfil (RF-22).</summary>
public class ClasificadorRangosTests
{
    // Perfil Tomate: temp 18-30, aire 60-80, suelo 35-70, luz 600-20000.
    private static readonly PerfilZona Tomate = new("Tomate", 18, 30, 60, 80, 35, 70, 600, 20_000, 2, 15);

    [Theory]
    [InlineData(17.9, EstadoRango.Bajo)]
    [InlineData(18, EstadoRango.Normal)]   // límite exacto: normal
    [InlineData(25, EstadoRango.Normal)]
    [InlineData(30, EstadoRango.Normal)]   // límite exacto: normal
    [InlineData(30.1, EstadoRango.Alto)]
    public void Temperatura_SeClasificaContraElPerfil_RF22(double temperatura, EstadoRango esperado)
    {
        var lectura = new LecturaActual(DateTime.UtcNow, temperatura, 70, 50, 800);

        Assert.Equal(esperado, ClasificadorRangos.Clasificar(Tomate, lectura).Temperatura);
    }

    [Fact]
    public void CadaVariableSeClasificaPorSeparado_RF22()
    {
        var lectura = new LecturaActual(DateTime.UtcNow, Temperatura: 25, HumedadAire: 85, HumedadSuelo: 20, Luz: 500);

        var rangos = ClasificadorRangos.Clasificar(Tomate, lectura);

        Assert.Equal(EstadoRango.Normal, rangos.Temperatura);
        Assert.Equal(EstadoRango.Alto, rangos.HumedadAire);
        Assert.Equal(EstadoRango.Bajo, rangos.HumedadSuelo);
        Assert.Equal(EstadoRango.Bajo, rangos.Luz);
    }
}
