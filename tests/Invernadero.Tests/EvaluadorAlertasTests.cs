using Invernadero.Web.Configuracion;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Alertas fuera de rango y su severidad (RF-36, RN-15, RN-16).</summary>
public class EvaluadorAlertasTests
{
    // Perfil Tomate: temp 18-30, aire 60-80, suelo 35-70, luz 600-20000.
    private static readonly PerfilZona Tomate = new("Tomate", 18, 30, 60, 80, 35, 70, 600, 20_000, 2, 15);
    private static readonly OpcionesReglas Opciones = new();
    private static readonly TimeOnly Mediodia = new(12, 0);

    private static IReadOnlyList<AlertaEvaluada> Evaluar(
        double temp = 25, double aire = 70, double suelo = 50, double luz = 800, TimeOnly? hora = null) =>
        EvaluadorAlertas.Evaluar(Tomate, new LecturaActual(DateTime.UtcNow, temp, aire, suelo, luz), Opciones, hora ?? Mediodia);

    [Fact]
    public void DentroDelRango_NoHayAlertas()
    {
        Assert.Empty(Evaluar());
        Assert.Empty(Evaluar(temp: 30, suelo: 35)); // en los límites exactos también es normal
    }

    [Fact]
    public void TemperaturaSobreElMaximo_EsAdvertenciaConElMaximoComoUmbral_RN15()
    {
        var alerta = Assert.Single(Evaluar(temp: 31));

        Assert.Equal(Variable.Temperatura, alerta.Variable);
        Assert.Equal(31, alerta.Valor);
        Assert.Equal(30, alerta.Umbral);
        Assert.Equal(Severidad.Advertencia, alerta.Severidad);
        Assert.Equal("Temperatura 31 °C supera el máximo de 30 °C", alerta.Mensaje);
    }

    [Theory]
    [InlineData(35, Severidad.Advertencia)]   // desviación exacta de 5 °C: todavía Advertencia
    [InlineData(35.1, Severidad.Critica)]     // más de 5 °C: Crítica
    [InlineData(13, Severidad.Advertencia)]   // 5 °C bajo el mínimo de 18
    [InlineData(12.9, Severidad.Critica)]
    public void Temperatura_CriticaSoloSiSeAlejaMasDe5Grados_RN16(double temperatura, Severidad esperada)
    {
        Assert.Equal(esperada, Assert.Single(Evaluar(temp: temperatura)).Severidad);
    }

    [Theory]
    [InlineData(20, Severidad.Advertencia)]   // 15 puntos bajo el mínimo de 35
    [InlineData(19.9, Severidad.Critica)]
    public void HumedadDelSuelo_CriticaSoloSiSeAlejaMasDe15Puntos_RN16(double suelo, Severidad esperada)
    {
        var alerta = Assert.Single(Evaluar(suelo: suelo));

        Assert.Equal(Variable.HumedadSuelo, alerta.Variable);
        Assert.Equal(35, alerta.Umbral);
        Assert.Equal(esperada, alerta.Severidad);
        Assert.Contains("está bajo el mínimo de 35 %", alerta.Mensaje);
    }

    [Theory]
    [InlineData(95, Severidad.Advertencia)]   // 15 puntos sobre el máximo de 80
    [InlineData(95.1, Severidad.Critica)]
    public void HumedadDelAire_CriticaSoloSiSeAlejaMasDe15Puntos_RN16(double aire, Severidad esperada)
    {
        Assert.Equal(esperada, Assert.Single(Evaluar(aire: aire)).Severidad);
    }

    [Fact]
    public void LuzMuyBajaDeDia_SiempreEsAdvertencia_RN16()
    {
        var alerta = Assert.Single(Evaluar(luz: 5));

        Assert.Equal(Variable.Luz, alerta.Variable);
        Assert.Equal(Severidad.Advertencia, alerta.Severidad);
    }

    [Theory]
    [InlineData(5, 59)]
    [InlineData(18, 0)]
    [InlineData(23, 30)]
    public void LuzBajaDeNoche_NoGeneraAlerta(int hora, int minuto)
    {
        Assert.Empty(Evaluar(luz: 20, hora: new TimeOnly(hora, minuto)));
    }

    [Fact]
    public void DeNoche_LasDemasVariablesSiSeEvaluan()
    {
        var alertas = Evaluar(temp: 40, luz: 20, hora: new TimeOnly(22, 0));

        Assert.Equal(Variable.Temperatura, Assert.Single(alertas).Variable);
    }

    [Fact]
    public void VariasVariablesFueraDeRango_GeneranUnaAlertaCadaUna()
    {
        var alertas = Evaluar(temp: 40, aire: 50, suelo: 10, luz: 100);

        Assert.Equal(4, alertas.Count);
        Assert.Equal([Variable.Temperatura, Variable.HumedadAire, Variable.HumedadSuelo, Variable.Luz], alertas.Select(a => a.Variable));
    }
}
