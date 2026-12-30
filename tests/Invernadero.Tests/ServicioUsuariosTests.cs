using Invernadero.Web.Configuracion;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>Reglas de negocio de usuarios (RF-03, RF-04, RF-05, HU-03, HU-04, HU-21, RN-21, RN-22, RNF-09).</summary>
public class ServicioUsuariosTests : IAsyncLifetime
{
    private readonly BaseDatosEnMemoria _bd = new();
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 9, 30, 15, 0, 0, TimeSpan.Zero));
    private InvernaderoDbContext _db = null!;
    private ServicioUsuarios _servicio = null!;

    public async Task InitializeAsync()
    {
        _db = _bd.CrearContexto();
        await DatosIniciales.SembrarAsync(_db, _reloj);
        _servicio = new ServicioUsuarios(_db, new PasswordHasher<Usuario>(), new ServicioEventos(_db, _reloj, new EstadoZonasCache(), new NotificadorFalso()), _reloj, Options.Create(new OpcionesInvernadero()));
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        _bd.Dispose();
    }

    private Task<Usuario> BuscarAsync(string correo) => _db.Usuarios.AsNoTracking().SingleAsync(u => u.Correo == correo);

    [Fact]
    public async Task CrearUsuario_GuardaCorreoEnMinusculasYPuedeIniciarSesion_HU03()
    {
        var resultado = await _servicio.CrearAsync(new DatosUsuario("Ana", "  Ana@Invernadero.LOCAL ", Rol.Operador, "Ana12345"), actorId: 1);

        Assert.True(resultado.Exito);
        var ana = await BuscarAsync("ana@invernadero.local");
        Assert.True(ana.Activo);
        Assert.NotEqual("Ana12345", ana.HashContrasena); // RNF-09
        Assert.NotNull(await _servicio.ValidarCredencialesAsync("ana@invernadero.local", "Ana12345"));
    }

    [Fact]
    public async Task CorreoRepetido_SinDistinguirMayusculas_Falla_HU03()
    {
        var resultado = await _servicio.CrearAsync(new DatosUsuario("Otro", "OPERADOR@invernadero.local", Rol.Operador, "Otro12345"), 1);

        Assert.False(resultado.Exito);
        Assert.Equal(nameof(DatosUsuario.Correo), resultado.Campo);
    }

    [Fact]
    public async Task ContrasenaCorta_Falla()
    {
        var resultado = await _servicio.CrearAsync(new DatosUsuario("Ana", "ana@invernadero.local", Rol.Operador, "corta1"), 1);

        Assert.False(resultado.Exito);
        Assert.Equal(nameof(DatosUsuario.Contrasena), resultado.Campo);
    }

    [Fact]
    public async Task CrearSinContrasena_Falla()
    {
        var resultado = await _servicio.CrearAsync(new DatosUsuario("Ana", "ana@invernadero.local", Rol.Operador, null), 1);

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task NoSePuedeDesactivarAlUltimoAdministrador_RN22()
    {
        var admin = await BuscarAsync("admin@invernadero.local");

        var resultado = await _servicio.CambiarEstadoAsync(admin.Id, activo: false, actorId: admin.Id);

        Assert.False(resultado.Exito);
        Assert.Equal(ServicioUsuarios.ErrorUltimoAdministrador, resultado.Error);
        Assert.True((await BuscarAsync("admin@invernadero.local")).Activo);
    }

    [Fact]
    public async Task NoSePuedeCambiarAOperadorAlUltimoAdministrador_RN22()
    {
        var admin = await BuscarAsync("admin@invernadero.local");

        var resultado = await _servicio.EditarAsync(admin.Id,
            new DatosUsuario(admin.Nombre, admin.Correo, Rol.Operador, null), admin.Id);

        Assert.False(resultado.Exito);
        Assert.Equal(Rol.Administrador, (await BuscarAsync("admin@invernadero.local")).Rol);
    }

    [Fact]
    public async Task ConOtroAdministradorActivo_SiSePuedeDesactivar_RN22()
    {
        await _servicio.CrearAsync(new DatosUsuario("Admin 2", "admin2@invernadero.local", Rol.Administrador, "Admin2345"), 1);
        var admin = await BuscarAsync("admin@invernadero.local");

        var resultado = await _servicio.CambiarEstadoAsync(admin.Id, activo: false, actorId: admin.Id);

        Assert.True(resultado.Exito);
    }

    [Fact]
    public async Task UsuarioDesactivado_NoValidaCredenciales_YNoSeElimina_RN21()
    {
        var operador = await BuscarAsync("operador@invernadero.local");

        await _servicio.CambiarEstadoAsync(operador.Id, activo: false, actorId: 1);

        Assert.Null(await _servicio.ValidarCredencialesAsync("operador@invernadero.local", "Operador123!"));
        Assert.False((await BuscarAsync("operador@invernadero.local")).Activo); // sigue existiendo
    }

    [Fact]
    public async Task EditarConContrasena_LaRestablece_SinContrasena_LaConserva()
    {
        var operador = await BuscarAsync("operador@invernadero.local");

        await _servicio.EditarAsync(operador.Id, new DatosUsuario("Operador", operador.Correo, Rol.Operador, null), 1);
        Assert.NotNull(await _servicio.ValidarCredencialesAsync(operador.Correo, "Operador123!"));

        await _servicio.EditarAsync(operador.Id, new DatosUsuario("Operador", operador.Correo, Rol.Operador, "NuevaClave1"), 1);
        Assert.Null(await _servicio.ValidarCredencialesAsync(operador.Correo, "Operador123!"));
        Assert.NotNull(await _servicio.ValidarCredencialesAsync(operador.Correo, "NuevaClave1"));
    }

    [Fact]
    public async Task CambiarContrasena_ConActualIncorrecta_Falla_HU21()
    {
        var operador = await BuscarAsync("operador@invernadero.local");

        var resultado = await _servicio.CambiarContrasenaAsync(operador.Id, "Equivocada1", "NuevaClave1");

        Assert.False(resultado.Exito);
        Assert.NotNull(await _servicio.ValidarCredencialesAsync(operador.Correo, "Operador123!"));
    }

    [Fact]
    public async Task CambiarContrasena_NuevaCorta_Falla_HU21()
    {
        var operador = await BuscarAsync("operador@invernadero.local");

        var resultado = await _servicio.CambiarContrasenaAsync(operador.Id, "Operador123!", "corta");

        Assert.False(resultado.Exito);
    }

    [Fact]
    public async Task CambiarContrasena_Correcta_FuncionaYLaAnteriorDejaDeServir_HU21()
    {
        var operador = await BuscarAsync("operador@invernadero.local");

        var resultado = await _servicio.CambiarContrasenaAsync(operador.Id, "Operador123!", "NuevaClave1");

        Assert.True(resultado.Exito);
        Assert.Null(await _servicio.ValidarCredencialesAsync(operador.Correo, "Operador123!"));
        Assert.NotNull(await _servicio.ValidarCredencialesAsync(operador.Correo, "NuevaClave1"));
    }

    [Fact]
    public async Task CadaCambio_QuedaEnLaBitacora()
    {
        await _servicio.CrearAsync(new DatosUsuario("Ana", "ana@invernadero.local", Rol.Operador, "Ana12345"), actorId: 1);

        var evento = await _db.EventosSistema.SingleAsync();
        Assert.Equal(TipoEvento.CambioConfiguracion, evento.Tipo);
        Assert.Equal(1, evento.UsuarioId);
        Assert.Contains("ana@invernadero.local", evento.Descripcion);
    }
}
