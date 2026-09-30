using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace Invernadero.Tests;

/// <summary>Datos iniciales (ESPECIFICACION_TECNICA.md §4.3, HU-05.3) y hash de contraseñas (RNF-09).</summary>
public class DatosInicialesTests : IDisposable
{
    private readonly BaseDatosEnMemoria _bd = new();
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 9, 29, 18, 0, 0, TimeSpan.Zero));

    public void Dispose() => _bd.Dispose();

    [Fact]
    public async Task CreaPerfilesZonasActuadoresYUsuarios_HU05()
    {
        using (var db = _bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, _reloj);
        }

        using var consulta = _bd.CrearContexto();
        Assert.Equal(3, await consulta.PerfilesCultivo.CountAsync());
        Assert.Equal(9, await consulta.Actuadores.CountAsync(a => !a.Encendido));
        Assert.Equal(2, await consulta.Usuarios.CountAsync());

        var zonas = await consulta.Zonas.Include(z => z.PerfilCultivo).OrderBy(z => z.Id).ToListAsync();
        Assert.Equal(["esp32-zona1", "sim-zona2", "sim-zona3"], zonas.Select(z => z.DispositivoId));
        Assert.Equal(["Tomate", "Lechuga", "Fresa"], zonas.Select(z => z.PerfilCultivo!.Nombre));
        Assert.All(zonas, z => Assert.True(z.Activa && z.Modo == ModoZona.Automatico));
    }

    [Fact]
    public async Task ContrasenaSeGuardaConHash_RNF09()
    {
        using (var db = _bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, _reloj);
        }

        using var consulta = _bd.CrearContexto();
        var admin = await consulta.Usuarios.SingleAsync(u => u.Correo == "admin@invernadero.local");

        Assert.NotEqual("Admin123!", admin.HashContrasena);
        var resultado = new PasswordHasher<Usuario>().VerifyHashedPassword(admin, admin.HashContrasena, "Admin123!");
        Assert.Equal(PasswordVerificationResult.Success, resultado);
        Assert.Equal(DateTimeKind.Utc, admin.FechaCreacionUtc.Kind);
    }

    [Fact]
    public async Task NoDuplicaDatosSiSeEjecutaDosVeces()
    {
        using (var db = _bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, _reloj);
        }
        using (var db = _bd.CrearContexto())
        {
            await DatosIniciales.SembrarAsync(db, _reloj);
        }

        using var consulta = _bd.CrearContexto();
        Assert.Equal(3, await consulta.Zonas.CountAsync());
        Assert.Equal(2, await consulta.Usuarios.CountAsync());
    }
}
