using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Datos;

/// <summary>
/// Datos de ejemplo que se cargan cuando la base de datos está vacía
/// (ESPECIFICACION_TECNICA.md §4.3, HU-05.3): 3 perfiles, 3 zonas con sus actuadores y 2 usuarios.
/// </summary>
public static class DatosIniciales
{
    public static async Task SembrarAsync(InvernaderoDbContext db, TimeProvider reloj, CancellationToken ct = default)
    {
        // Si ya hay perfiles, la BD ya fue inicializada: no se duplica nada.
        if (await db.PerfilesCultivo.AnyAsync(ct))
        {
            return;
        }

        var ahoraUtc = reloj.GetUtcNow().UtcDateTime;

        var tomate = CrearPerfil("Tomate", temp: (18, 30), humAire: (60, 80), humSuelo: (35, 70), luzMin: 600);
        var lechuga = CrearPerfil("Lechuga", temp: (15, 24), humAire: (60, 85), humSuelo: (45, 80), luzMin: 400);
        var fresa = CrearPerfil("Fresa", temp: (15, 26), humAire: (60, 80), humSuelo: (40, 75), luzMin: 500);

        db.PerfilesCultivo.AddRange(tomate, lechuga, fresa);

        db.Zonas.AddRange(
            CrearZona("Zona 1 · Tomate", "esp32-zona1", tomate, ahoraUtc),
            CrearZona("Zona 2 · Lechuga", "sim-zona2", lechuga, ahoraUtc),
            CrearZona("Zona 3 · Fresa", "sim-zona3", fresa, ahoraUtc));

        // Usuarios de desarrollo (CLAUDE.md §9). La contraseña se guarda con hash (RNF-09).
        var hasher = new PasswordHasher<Usuario>();
        db.Usuarios.AddRange(
            CrearUsuario("Administrador", "admin@invernadero.local", "Admin123!", Rol.Administrador, hasher, ahoraUtc),
            CrearUsuario("Operador", "operador@invernadero.local", "Operador123!", Rol.Operador, hasher, ahoraUtc));

        await db.SaveChangesAsync(ct);
    }

    private static PerfilCultivo CrearPerfil(
        string nombre, (double Min, double Max) temp, (double Min, double Max) humAire,
        (double Min, double Max) humSuelo, double luzMin) => new()
    {
        Nombre = nombre,
        TempMin = temp.Min,
        TempMax = temp.Max,
        HumAireMin = humAire.Min,
        HumAireMax = humAire.Max,
        HumSueloMin = humSuelo.Min,
        HumSueloMax = humSuelo.Max,
        LuzMin = luzMin,
        LuzMax = 20_000,
        DuracionRiegoMin = 2,
        EsperaRiegoMin = 15
    };

    private static Zona CrearZona(string nombre, string dispositivoId, PerfilCultivo perfil, DateTime ahoraUtc) => new()
    {
        Nombre = nombre,
        DispositivoId = dispositivoId,
        PerfilCultivo = perfil,
        Modo = ModoZona.Automatico,
        Activa = true,
        CaudalLitrosPorMinuto = 2.0,
        // Los 3 actuadores de cada zona empiezan apagados.
        Actuadores = Enum.GetValues<TipoActuador>()
            .Select(tipo => new Actuador { Tipo = tipo, Encendido = false, UltimoCambioUtc = ahoraUtc })
            .ToList()
    };

    private static Usuario CrearUsuario(
        string nombre, string correo, string contrasena, Rol rol, PasswordHasher<Usuario> hasher, DateTime ahoraUtc)
    {
        var usuario = new Usuario
        {
            Nombre = nombre,
            Correo = correo.ToLowerInvariant(),
            Rol = rol,
            Activo = true,
            FechaCreacionUtc = ahoraUtc
        };
        usuario.HashContrasena = hasher.HashPassword(usuario, contrasena);
        return usuario;
    }
}
