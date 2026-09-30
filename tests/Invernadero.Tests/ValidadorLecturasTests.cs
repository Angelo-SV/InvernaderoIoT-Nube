using System.Globalization;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Validación de lecturas MQTT (RF-14, RF-16, RN-03, RN-23, RNF-15).</summary>
public class ValidadorLecturasTests
{
    private const string Dispositivo = "esp32-zona1";

    // Solo esp32-zona1 tiene zona activa (Id 1). "sim-inactiva" representa una zona desactivada.
    private static int? BuscarZonaActiva(string dispositivoId) => dispositivoId == Dispositivo ? 1 : null;

    private static string Json(
        string dispositivo = Dispositivo, double temperatura = 26.4, double humedadAire = 68,
        double humedadSuelo = 41, double luz = 820)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $$"""{"dispositivoId":"{{dispositivo}}","temperatura":{{temperatura}},"humedadAire":{{humedadAire}},"humedadSuelo":{{humedadSuelo}},"luz":{{luz}}}""");
    }

    [Fact]
    public void LecturaCorrecta_EsValida_ConSuZona()
    {
        var resultado = ValidadorLecturas.ValidarLectura(Dispositivo, Json(), BuscarZonaActiva);

        Assert.True(resultado.EsValida);
        Assert.Equal(1, resultado.ZonaId);
        Assert.Equal(26.4, resultado.Mensaje!.Temperatura);
        Assert.Equal(820, resultado.Mensaje.Luz);
    }

    [Theory]
    [InlineData("{\"x\":")]
    [InlineData("esto no es json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1,2,3]")]
    public void JsonInvalido_SeDescarta_RF14(string json)
    {
        var resultado = ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva);

        Assert.False(resultado.EsValida);
        Assert.NotNull(resultado.Motivo);
    }

    [Fact]
    public void CampoFaltante_SeDescarta_RF14()
    {
        var json = """{"dispositivoId":"esp32-zona1","temperatura":26.4,"humedadAire":68,"humedadSuelo":41}""";

        var resultado = ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva);

        Assert.False(resultado.EsValida);
    }

    [Fact]
    public void ValorNulo_SeDescarta_RF14()
    {
        var json = """{"dispositivoId":"esp32-zona1","temperatura":null,"humedadAire":68,"humedadSuelo":41,"luz":820}""";

        Assert.False(ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva).EsValida);
    }

    [Fact]
    public void NumeroComoTexto_SeDescarta_RF14()
    {
        var json = """{"dispositivoId":"esp32-zona1","temperatura":"26.4","humedadAire":68,"humedadSuelo":41,"luz":820}""";

        Assert.False(ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva).EsValida);
    }

    [Fact]
    public void CamposExtra_SeIgnoran()
    {
        var json = """{"dispositivoId":"esp32-zona1","temperatura":26.4,"humedadAire":68,"humedadSuelo":41,"luz":820,"version":2}""";

        Assert.True(ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva).EsValida);
    }

    [Fact]
    public void DispositivoDelJsonNoCoincideConElTopic_SeDescarta_RF16()
    {
        var resultado = ValidadorLecturas.ValidarLectura(Dispositivo, Json(dispositivo: "sim-zona2"), BuscarZonaActiva);

        Assert.False(resultado.EsValida);
        Assert.Contains("no coincide", resultado.Motivo);
    }

    [Theory]
    [InlineData("dispositivo-desconocido")]
    [InlineData("sim-inactiva")]
    public void ZonaInexistenteOInactiva_SeDescarta_RF08(string dispositivo)
    {
        var resultado = ValidadorLecturas.ValidarLectura(dispositivo, Json(dispositivo: dispositivo), BuscarZonaActiva);

        Assert.False(resultado.EsValida);
        Assert.Contains("zona activa", resultado.Motivo);
    }

    // Límites exactos: son válidos (RN-03 usa rangos inclusivos).
    [Theory]
    [InlineData(-10, 50, 50, 500)]
    [InlineData(60, 50, 50, 500)]
    [InlineData(25, 0, 50, 500)]
    [InlineData(25, 100, 50, 500)]
    [InlineData(25, 50, 0, 500)]
    [InlineData(25, 50, 100, 500)]
    [InlineData(25, 50, 50, 0)]
    [InlineData(25, 50, 50, 100000)]
    public void ValorEnElLimiteFisico_EsValido_RN23(double temp, double humAire, double humSuelo, double luz)
    {
        var json = Json(temperatura: temp, humedadAire: humAire, humedadSuelo: humSuelo, luz: luz);

        Assert.True(ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva).EsValida);
    }

    // Justo afuera de cada límite: se descarta.
    [Theory]
    [InlineData(-10.1, 50, 50, 500, "temperatura")]
    [InlineData(60.1, 50, 50, 500, "temperatura")]
    [InlineData(25, -0.1, 50, 500, "humedadAire")]
    [InlineData(25, 100.1, 50, 500, "humedadAire")]
    [InlineData(25, 50, -0.1, 500, "humedadSuelo")]
    [InlineData(25, 50, 100.1, 500, "humedadSuelo")]
    [InlineData(25, 50, 50, -0.1, "luz")]
    [InlineData(25, 50, 50, 100000.1, "luz")]
    public void ValorFueraDelRangoFisico_SeDescarta_RN23(
        double temp, double humAire, double humSuelo, double luz, string campoEsperado)
    {
        var json = Json(temperatura: temp, humedadAire: humAire, humedadSuelo: humSuelo, luz: luz);

        var resultado = ValidadorLecturas.ValidarLectura(Dispositivo, json, BuscarZonaActiva);

        Assert.False(resultado.EsValida);
        Assert.Contains(campoEsperado, resultado.Motivo);
    }

    [Fact]
    public void EstadoCorrecto_EsValido_RF17()
    {
        var json = """{"dispositivoId":"esp32-zona1","comandoId":null,"riego":true,"ventilacion":false,"iluminacion":true}""";

        var resultado = ValidadorLecturas.ValidarEstado(Dispositivo, json, BuscarZonaActiva);

        Assert.True(resultado.EsValida);
        Assert.True(resultado.Mensaje!.Riego);
        Assert.Null(resultado.Mensaje.ComandoId);
    }

    [Fact]
    public void EstadoIncompleto_SeDescarta()
    {
        var json = """{"dispositivoId":"esp32-zona1","riego":true}""";

        Assert.False(ValidadorLecturas.ValidarEstado(Dispositivo, json, BuscarZonaActiva).EsValida);
    }
}
