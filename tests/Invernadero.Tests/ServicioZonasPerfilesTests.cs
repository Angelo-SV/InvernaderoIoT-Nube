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
        _servicio = new ServicioZonasPerfiles(_db, _cache, new ServicioEventos(_db, _reloj, _cache, new NotificadorFalso()), _reloj);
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

    // ---------------- Zonas ----------------

    private async Task<int> IdPerfilAsync(string nombre) => (await BuscarPerfilAsync(nombre)).Id;

    [Fact]
    public async Task CrearZona_TieneTresActuadoresApagados_YApareceEnLaCache_HU05()
    {
        var datos = new DatosZona("Zona 4 · Chile", "Nueva", "sim-zona4", await IdPerfilAsync("Tomate"), 2.5);

        var resultado = await _servicio.CrearZonaAsync(datos, actorId: 1);

        Assert.True(resultado.Exito);
        var zona = await _db.Zonas.AsNoTracking().Include(z => z.Actuadores).SingleAsync(z => z.DispositivoId == "sim-zona4");
        Assert.True(zona.Activa);
        Assert.Equal(ModoZona.Automatico, zona.Modo);
        Assert.Equal(3, zona.Actuadores.Count);
        Assert.All(zona.Actuadores, a => Assert.False(a.Encendido));
        Assert.Equal(zona.Id, _cache.BuscarZonaActivaPorDispositivo("sim-zona4"));
    }

    [Theory]
    [InlineData("zona 1 · tomate", "otro-dispositivo", nameof(DatosZona.Nombre))]
    [InlineData("Zona nueva", "SIM-ZONA2", nameof(DatosZona.DispositivoId))]
    public async Task NombreODispositivoRepetido_Falla_HU05(string nombre, string dispositivo, string campo)
    {
        var datos = new DatosZona(nombre, null, dispositivo, await IdPerfilAsync("Tomate"), 2);

        var resultado = await _servicio.CrearZonaAsync(datos, 1);

        Assert.False(resultado.Exito);
        Assert.Equal(campo, resultado.Campo);
    }

    [Theory]
    [InlineData("", 2, nameof(DatosZona.DispositivoId))]
    [InlineData("con espacio", 2, nameof(DatosZona.DispositivoId))]
    [InlineData("zona/5", 2, nameof(DatosZona.DispositivoId))]
    [InlineData("sim-zona5", 0, nameof(DatosZona.CaudalLitrosPorMinuto))]
    [InlineData("sim-zona5", 100.5, nameof(DatosZona.CaudalLitrosPorMinuto))]
    public async Task DatosInvalidos_Fallan(string dispositivo, double caudal, string campo)
    {
        var datos = new DatosZona("Zona 5", null, dispositivo, await IdPerfilAsync("Tomate"), caudal);

        var resultado = await _servicio.CrearZonaAsync(datos, 1);

        Assert.Equal(campo, resultado.Campo);
    }

    [Fact]
    public async Task ZonaSinPerfilValido_Falla_HU07()
    {
        var resultado = await _servicio.CrearZonaAsync(new DatosZona("Zona 5", null, "sim-zona5", 999, 2), 1);

        Assert.False(resultado.Exito);
        Assert.Equal(nameof(DatosZona.PerfilCultivoId), resultado.Campo);
    }

    [Fact]
    public async Task DesactivarZona_LaQuitaDeLaCache_YSuDispositivoYaNoSeAcepta_RF08()
    {
        var zona3 = await _db.Zonas.AsNoTracking().SingleAsync(z => z.DispositivoId == "sim-zona3");

        var resultado = await _servicio.CambiarEstadoZonaAsync(zona3.Id, activa: false, actorId: 1);

        Assert.True(resultado.Exito);
        Assert.Null(_cache.BuscarZonaActivaPorDispositivo("sim-zona3"));
        Assert.DoesNotContain(_cache.ObtenerInstantaneas(), z => z.ZonaId == zona3.Id);

        // Una lectura de ese dispositivo ahora se descarta.
        var json = """{"dispositivoId":"sim-zona3","temperatura":22,"humedadAire":68,"humedadSuelo":55,"luz":850}""";
        Assert.False(ValidadorLecturas.ValidarLectura("sim-zona3", json, _cache.BuscarZonaActivaPorDispositivo).EsValida);

        // Al reactivarla vuelve a aceptarse.
        await _servicio.CambiarEstadoZonaAsync(zona3.Id, activa: true, actorId: 1);
        Assert.Equal(zona3.Id, _cache.BuscarZonaActivaPorDispositivo("sim-zona3"));
    }

    [Fact]
    public async Task EditarZona_CambiaPerfilYDispositivo_EnLaCache_RF07_RF11()
    {
        var zona2 = await _db.Zonas.AsNoTracking().SingleAsync(z => z.DispositivoId == "sim-zona2");
        var datos = new DatosZona("Zona 2 · Fresa", null, "sim-zona2b", await IdPerfilAsync("Fresa"), 3);

        var resultado = await _servicio.EditarZonaAsync(zona2.Id, datos, 1);

        Assert.True(resultado.Exito);
        Assert.Null(_cache.BuscarZonaActivaPorDispositivo("sim-zona2"));
        Assert.Equal(zona2.Id, _cache.BuscarZonaActivaPorDispositivo("sim-zona2b"));
        var instantanea = _cache.ObtenerInstantaneas().Single(z => z.ZonaId == zona2.Id);
        Assert.Equal("Fresa", instantanea.Perfil.Nombre);
        Assert.Equal("Zona 2 · Fresa", instantanea.Nombre);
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
