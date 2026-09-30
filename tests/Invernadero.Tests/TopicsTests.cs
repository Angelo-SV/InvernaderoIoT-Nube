using Invernadero.Compartido.Mqtt;

namespace Invernadero.Tests;

/// <summary>Construcción y lectura de topics MQTT (RF-16).</summary>
public class TopicsTests
{
    private const string Prefijo = "fidelitas-sc935-invernadero";

    [Fact]
    public void ConstruyeLosTopicsConElFormatoDeLaEspecificacion()
    {
        Assert.Equal("fidelitas-sc935-invernadero/esp32-zona1/lecturas", Topics.Lecturas(Prefijo, "esp32-zona1"));
        Assert.Equal("fidelitas-sc935-invernadero/sim-zona2/comandos", Topics.Comandos(Prefijo, "sim-zona2"));
        Assert.Equal("fidelitas-sc935-invernadero/sim-zona3/estado", Topics.Estado(Prefijo, "sim-zona3"));
        Assert.Equal("fidelitas-sc935-invernadero/+/lecturas", Topics.SuscripcionLecturas(Prefijo));
        Assert.Equal("fidelitas-sc935-invernadero/+/estado", Topics.SuscripcionEstado(Prefijo));
    }

    [Theory]
    [InlineData("fidelitas-sc935-invernadero/esp32-zona1/lecturas", "esp32-zona1", TipoTopic.Lecturas)]
    [InlineData("fidelitas-sc935-invernadero/sim-zona2/estado", "sim-zona2", TipoTopic.Estado)]
    [InlineData("fidelitas-sc935-invernadero/sim-zona3/comandos", "sim-zona3", TipoTopic.Comandos)]
    public void IdentificaElDispositivoYElTipoDesdeElTopic_RF16(string topic, string dispositivoEsperado, TipoTopic tipoEsperado)
    {
        var ok = Topics.IntentarLeer(topic, Prefijo, out var dispositivoId, out var tipo);

        Assert.True(ok);
        Assert.Equal(dispositivoEsperado, dispositivoId);
        Assert.Equal(tipoEsperado, tipo);
    }

    [Theory]
    [InlineData("otro-prefijo/esp32-zona1/lecturas")]
    [InlineData("fidelitas-sc935-invernadero/esp32-zona1/otra-cosa")]
    [InlineData("fidelitas-sc935-invernadero/esp32-zona1")]
    [InlineData("fidelitas-sc935-invernadero//lecturas")]
    [InlineData("fidelitas-sc935-invernadero/a/b/lecturas")]
    public void RechazaTopicsConFormatoIncorrecto(string topic)
    {
        Assert.False(Topics.IntentarLeer(topic, Prefijo, out _, out _));
    }
}
