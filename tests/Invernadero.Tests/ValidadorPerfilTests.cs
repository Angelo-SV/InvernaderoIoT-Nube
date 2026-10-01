using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;

namespace Invernadero.Tests;

/// <summary>Validación de perfiles de cultivo (RF-09, RF-12, RN-03, HU-06).</summary>
public class ValidadorPerfilTests
{
    // Perfil "Tomate" de los datos iniciales: es válido.
    private static PerfilCultivo PerfilValido() => new()
    {
        Nombre = "Tomate",
        TempMin = 18, TempMax = 30,
        HumAireMin = 60, HumAireMax = 80,
        HumSueloMin = 35, HumSueloMax = 70,
        LuzMin = 600, LuzMax = 20_000,
        DuracionRiegoMin = 2, EsperaRiegoMin = 15
    };

    [Fact]
    public void PerfilCorrecto_NoTieneErrores()
    {
        Assert.Empty(ValidadorPerfil.Validar(PerfilValido()));
    }

    [Theory]
    [InlineData(nameof(PerfilCultivo.TempMax), 30, 30)]   // igual: no se permite
    [InlineData(nameof(PerfilCultivo.TempMax), 30, 20)]   // mayor
    [InlineData(nameof(PerfilCultivo.HumAireMax), 80, 80)]
    [InlineData(nameof(PerfilCultivo.HumSueloMax), 70, 10)]
    [InlineData(nameof(PerfilCultivo.LuzMax), 5000, 5000)]
    public void MinimoMayorOIgualQueMaximo_EsError_HU06(string campoMaxEsperado, double minimo, double maximo)
    {
        var perfil = PerfilValido();
        switch (campoMaxEsperado)
        {
            case nameof(PerfilCultivo.TempMax): perfil.TempMin = minimo; perfil.TempMax = maximo; break;
            case nameof(PerfilCultivo.HumAireMax): perfil.HumAireMin = minimo; perfil.HumAireMax = maximo; break;
            case nameof(PerfilCultivo.HumSueloMax): perfil.HumSueloMin = minimo; perfil.HumSueloMax = maximo; break;
            case nameof(PerfilCultivo.LuzMax): perfil.LuzMin = minimo; perfil.LuzMax = maximo; break;
        }

        var errores = ValidadorPerfil.Validar(perfil);

        var error = Assert.Single(errores);
        Assert.Equal(campoMaxEsperado, error.Campo);
    }

    [Fact]
    public void ValoresFueraDelRangoFisico_SonError_RN03()
    {
        var perfil = PerfilValido();
        perfil.TempMin = -10.5;     // < -10
        perfil.HumAireMax = 101;    // > 100
        perfil.HumSueloMin = -1;    // < 0
        perfil.LuzMax = 100_001;    // > 100 000

        var campos = ValidadorPerfil.Validar(perfil).Select(e => e.Campo).ToList();

        Assert.Contains(nameof(PerfilCultivo.TempMin), campos);
        Assert.Contains(nameof(PerfilCultivo.HumAireMax), campos);
        Assert.Contains(nameof(PerfilCultivo.HumSueloMin), campos);
        Assert.Contains(nameof(PerfilCultivo.LuzMax), campos);
    }

    [Fact]
    public void LimitesFisicosExactos_SonValidos_RN03()
    {
        var perfil = PerfilValido();
        perfil.TempMin = -10; perfil.TempMax = 60;
        perfil.HumAireMin = 0; perfil.HumAireMax = 100;
        perfil.LuzMin = 0; perfil.LuzMax = 100_000;

        Assert.Empty(ValidadorPerfil.Validar(perfil));
    }

    [Theory]
    [InlineData(0, 15, nameof(PerfilCultivo.DuracionRiegoMin))]
    [InlineData(61, 15, nameof(PerfilCultivo.DuracionRiegoMin))]
    [InlineData(2, -1, nameof(PerfilCultivo.EsperaRiegoMin))]
    [InlineData(2, 1441, nameof(PerfilCultivo.EsperaRiegoMin))]
    public void DuracionYEsperaDelRiegoFueraDeLimites_SonError_RF12(int duracion, int espera, string campo)
    {
        var perfil = PerfilValido();
        perfil.DuracionRiegoMin = duracion;
        perfil.EsperaRiegoMin = espera;

        Assert.Equal(campo, Assert.Single(ValidadorPerfil.Validar(perfil)).Campo);
    }

    [Fact]
    public void NombreVacio_EsError()
    {
        var perfil = PerfilValido();
        perfil.Nombre = "  ";

        Assert.Equal(nameof(PerfilCultivo.Nombre), Assert.Single(ValidadorPerfil.Validar(perfil)).Campo);
    }
}
