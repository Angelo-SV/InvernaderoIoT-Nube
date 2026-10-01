using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>
/// Zonas y perfiles de cultivo con BD SQLite en memoria y la caché real
/// (RF-06 a RF-12, HU-05 a HU-07, RN-01 a RN-03).
/// </summary>
public class ServicioZonasPerfilesTests : IAsyncLifetime
{
    private readonly BaseDatosEnMemoria _bd = new();
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 9, 30, 15, 0, 0, TimeSpan.Zero));
    private readonly EstadoZonasCache _cache = new();
    private InvernaderoDbContext _db = null!;
    private ServicioZonasPerfiles _servicio = null!;

    public async Task InitializeAsync()
    {
        _db = _bd.CrearContexto();
        await DatosIniciales.SembrarAsync(_db, _reloj);
        await _cache.InicializarAsync(_db);
        _servicio = new ServicioZonasPerfiles(_db, _cache, new ServicioEventos(_db, _reloj));
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        _bd.Dispose();
    }

    private static PerfilCultivo Perfil(string nombre) => new()
    {
        Nombre = nombre,
        TempMin = 16, TempMax = 27,
        HumAireMin = 55, HumAireMax = 85,
        HumSueloMin = 40, HumSueloMax = 75,
        LuzMin = 500, LuzMax = 20_000,
        DuracionRiegoMin = 3, EsperaRiegoMin = 20
    };

    private async Task<PerfilCultivo> BuscarPerfilAsync(string nombre) =>
        await _db.PerfilesCultivo.AsNoTracking().SingleAsync(p => p.Nombre == nombre);

    // ---------------- Perfiles ----------------

    [Fact]
    public async Task CrearPerfil_Valido_SeGuarda_RF09()
    {
        var resultado = await _servicio.CrearPerfilAsync(Perfil("Chile"), actorId: 1);

        Assert.True(resultado.Exito);
        var chile = await BuscarPerfilAsync("Chile");
        Assert.Equal(3, chile.DuracionRiegoMin);
        Assert.Equal(20, chile.EsperaRiegoMin);
    }

    [Fact]
    public async Task CrearPerfil_ConMinimoMayorQueMaximo_NoSeGuarda_HU06()
    {
        var perfil = Perfil("Chile");
        perfil.TempMin = 30;
        perfil.TempMax = 20;

        var resultado = await _servicio.CrearPerfilAsync(perfil, 1);

        Assert.False(resultado.Exito);
        Assert.False(await _db.PerfilesCultivo.AnyAsync(p => p.Nombre == "Chile"));
    }

    [Fact]
    public async Task CrearPerfil_ConNombreRepetido_Falla()
    {
        var resultado = await _servicio.CrearPerfilAsync(Perfil("tomate"), 1);

        Assert.False(resultado.Exito);
        Assert.Equal(nameof(PerfilCultivo.Nombre), resultado.Campo);
    }

    [Fact]
    public async Task EditarPerfil_ActualizaLaCopiaEnLaCache_HU06()
    {
        var tomate = await BuscarPerfilAsync("Tomate");
        var datos = Perfil("Tomate");
        datos.TempMax = 32.5;

        var resultado = await _servicio.EditarPerfilAsync(tomate.Id, datos, 1);

        Assert.True(resultado.Exito);
        var zona1 = _cache.ObtenerInstantaneas().Single(z => z.DispositivoId == "esp32-zona1");
        Assert.Equal(32.5, zona1.Perfil.TempMax);
        Assert.Equal(3, zona1.Perfil.DuracionRiegoMin);
    }

    [Fact]
    public async Task CambiosDePerfil_QuedanEnLaBitacora()
    {
        await _servicio.CrearPerfilAsync(Perfil("Chile"), actorId: 1);

        var evento = await _db.EventosSistema.SingleAsync();
        Assert.Equal(TipoEvento.CambioConfiguracion, evento.Tipo);
        Assert.Contains("Chile", evento.Descripcion);
    }
}
