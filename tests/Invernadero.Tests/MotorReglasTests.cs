using Invernadero.Web.Configuracion;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Motor de reglas automáticas (RF-32 a RF-35, RN-06 a RN-09, RN-11, RN-12).</summary>
public class MotorReglasTests
{
    // Perfil Tomate: temp 18-30, aire 60-80, suelo 35-70, luz 600-20000; riego 2 min, espera 15 min.
    private static readonly PerfilZona Tomate = new("Tomate", 18, 30, 60, 80, 35, 70, 600, 20_000, 2, 15);
    private static readonly DateTime Ahora = new(2026, 9, 30, 18, 0, 0, DateTimeKind.Utc);
    private static readonly TimeOnly Mediodia = new(12, 0);

    // Lectura "normal": nada fuera de rango, así cada prueba cambia solo lo que le interesa.
    private static LecturaActual Lectura(double temp = 25, double suelo = 50, double luz = 800) =>
        new(Ahora, temp, 70, suelo, luz);

    private static EntradaReglas Entrada(
        LecturaActual? lectura = null,
        ModoZona modo = ModoZona.Automatico,
        bool riego = false, bool ventilacion = false, bool iluminacion = false,
        TipoActuador? pendiente = null,
        DateTime? ultimoFinRiego = null,
        TimeOnly? hora = null) =>
        new(modo, Tomate, lectura ?? Lectura(),
            new Dictionary<TipoActuador, EstadoActuadorReglas>
            {
                [TipoActuador.Riego] = new(riego, pendiente == TipoActuador.Riego),
                [TipoActuador.Ventilacion] = new(ventilacion, pendiente == TipoActuador.Ventilacion),
                [TipoActuador.Iluminacion] = new(iluminacion, pendiente == TipoActuador.Iluminacion)
            },
            ultimoFinRiego, Ahora, hora ?? Mediodia, new OpcionesReglas());

    // ---------------- Modo y pendientes ----------------

    [Fact]
    public void ModoManual_NoTomaDecisiones_RN11()
    {
        // Todo fuera de rango, pero en Manual el sistema no actúa.
        var entrada = Entrada(Lectura(temp: 40, suelo: 10, luz: 100), modo: ModoZona.Manual);

        Assert.Empty(MotorReglas.Evaluar(entrada));
    }

    [Fact]
    public void ActuadorConComandoPendiente_NoRecibeDecisiones()
    {
        var entrada = Entrada(Lectura(suelo: 10), pendiente: TipoActuador.Riego);

        Assert.DoesNotContain(MotorReglas.Evaluar(entrada), d => d.Actuador == TipoActuador.Riego);
    }

    [Fact]
    public void LecturaNormal_NoTomaDecisiones()
    {
        Assert.Empty(MotorReglas.Evaluar(Entrada()));
    }

    // ---------------- Riego (RN-07) ----------------

    [Fact]
    public void RiegoSeEnciende_CuandoSueloBajoMinimo_RN07()
    {
        var decision = Assert.Single(MotorReglas.Evaluar(Entrada(Lectura(suelo: 28))));

        Assert.Equal(TipoActuador.Riego, decision.Actuador);
        Assert.True(decision.Encender);
        Assert.Equal("RN-07", decision.Regla);
        Assert.Equal(28, decision.ValorObservado);
        Assert.Equal("Humedad del suelo 28 % < mínimo 35 % (RN-07)", decision.Motivo);
    }

    [Fact]
    public void RiegoNoSeEnciende_EnElMinimoExacto_RN07()
    {
        Assert.Empty(MotorReglas.Evaluar(Entrada(Lectura(suelo: 35))));
    }

    [Fact]
    public void RiegoNoSeEnciende_DentroDeLaEspera_RN07()
    {
        var entrada = Entrada(Lectura(suelo: 20), ultimoFinRiego: Ahora.AddMinutes(-14));

        Assert.Empty(MotorReglas.Evaluar(entrada));
    }

    [Fact]
    public void RiegoSeEnciende_AlCumplirseLaEspera_RN07()
    {
        var entrada = Entrada(Lectura(suelo: 20), ultimoFinRiego: Ahora.AddMinutes(-15));

        Assert.Equal(TipoActuador.Riego, Assert.Single(MotorReglas.Evaluar(entrada)).Actuador);
    }

    [Fact]
    public void RiegoYaEncendido_NoSeRepiteNiSeApaga_RN07()
    {
        // El motor nunca apaga el riego: lo apaga el supervisor al cumplirse la duración.
        Assert.Empty(MotorReglas.Evaluar(Entrada(Lectura(suelo: 20), riego: true)));
        Assert.Empty(MotorReglas.Evaluar(Entrada(Lectura(suelo: 80), riego: true)));
    }

    // ---------------- Ventilación (RN-08), máximo 30 °C ----------------

    [Fact]
    public void VentilacionSeEnciende_A30_1_ConMaximo30_RN08()
    {
        var decision = Assert.Single(MotorReglas.Evaluar(Entrada(Lectura(temp: 30.1))));

        Assert.Equal(TipoActuador.Ventilacion, decision.Actuador);
        Assert.True(decision.Encender);
        Assert.Equal("RN-08", decision.Regla);
        Assert.Contains("30.1 °C > máximo 30 °C", decision.Motivo);
    }

    [Fact]
    public void VentilacionNoSeEnciende_A30Exactos_RN08()
    {
        Assert.Empty(MotorReglas.Evaluar(Entrada(Lectura(temp: 30))));
    }

    [Fact]
    public void VentilacionSigueEncendida_A28_5_RN08()
    {
        Assert.Empty(MotorReglas.Evaluar(Entrada(Lectura(temp: 28.5), ventilacion: true)));
    }

    [Fact]
    public void VentilacionSeApaga_A28_RN08()
    {
        var decision = Assert.Single(MotorReglas.Evaluar(Entrada(Lectura(temp: 28), ventilacion: true)));

        Assert.Equal(TipoActuador.Ventilacion, decision.Actuador);
        Assert.False(decision.Encender);
        Assert.Contains("(RN-08)", decision.Motivo);
    }

    // ---------------- Iluminación (RN-09), mínimo 600 lx, franja 06:00-18:00 hora CR ----------------

    [Fact]
    public void LuzSeEnciende_DeDiaBajoElMinimo_RN09()
    {
        var decision = Assert.Single(MotorReglas.Evaluar(Entrada(Lectura(luz: 350))));

        Assert.Equal(TipoActuador.Iluminacion, decision.Actuador);
        Assert.True(decision.Encender);
        Assert.Equal("RN-09", decision.Regla);
    }

    [Theory]
    [InlineData(5, 59)]
    [InlineData(18, 0)]   // 18:00 ya está fuera de la franja
    [InlineData(23, 0)]
    public void LuzNoSeEnciende_FueraDeLaFranja_RN09(int hora, int minuto)
    {
        var entrada = Entrada(Lectura(luz: 20), hora: new TimeOnly(hora, minuto));

        Assert.Empty(MotorReglas.Evaluar(entrada));
    }

    [Fact]
    public void LuzSeEnciende_ALas6Exactas_RN09()
    {
        var entrada = Entrada(Lectura(luz: 20), hora: new TimeOnly(6, 0));

        Assert.True(Assert.Single(MotorReglas.Evaluar(entrada)).Encender);
    }

    [Fact]
    public void LuzSeApaga_FueraDeLaFranja_RN09()
    {
        var entrada = Entrada(Lectura(luz: 20), iluminacion: true, hora: new TimeOnly(18, 30));

        var decision = Assert.Single(MotorReglas.Evaluar(entrada));
        Assert.False(decision.Encender);
        Assert.Contains("Fuera del horario de luz 06:00–18:00", decision.Motivo);
    }

    [Fact]
    public void LuzSigueEncendida_EnMinimoMas99_RN09()
    {
        Assert.Empty(MotorReglas.Evaluar(Entrada(Lectura(luz: 699), iluminacion: true)));
    }

    [Fact]
    public void LuzSeApaga_AlLlegarAMinimoMas100_RN09()
    {
        var decision = Assert.Single(MotorReglas.Evaluar(Entrada(Lectura(luz: 700), iluminacion: true)));

        Assert.False(decision.Encender);
        Assert.Contains("(RN-09)", decision.Motivo);
    }

    // ---------------- Varias reglas a la vez ----------------

    [Fact]
    public void VariasReglas_PuedenDecidirEnLaMismaLectura()
    {
        var decisiones = MotorReglas.Evaluar(Entrada(Lectura(temp: 33, suelo: 20, luz: 100)));

        Assert.Equal(3, decisiones.Count);
        Assert.All(decisiones, d => Assert.True(d.Encender));
    }
}
