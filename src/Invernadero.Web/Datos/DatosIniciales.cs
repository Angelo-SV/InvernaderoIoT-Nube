using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Datos;

/// <summary>
/// Datos de ejemplo que se cargan cuando la base de datos está vacía
/// (ESPECIFICACION_TECNICA.md §4.3, HU-05.3): 3 perfiles, 3 zonas con sus actuadores y los usuarios iniciales.
/// En Development son los usuarios de CLAUDE.md §9; en Production los decide
/// <see cref="InicializadorBaseDatos"/> (admin con contraseña de variable de entorno + usuario demo, §11).
/// </summary>
public static class DatosIniciales
{
    /// <summary>Un usuario que se crea junto con los datos iniciales.</summary>
    public record UsuarioInicial(string Nombre, string Correo, string Contrasena, Rol Rol);

    /// <summary>Usuarios de desarrollo (CLAUDE.md §9). Nunca se crean en Production.</summary>
    public static readonly IReadOnlyList<UsuarioInicial> UsuariosDesarrollo =
    [
        new("Administrador", "admin@invernadero.local", "Admin123!", Rol.Administrador),
        new("Operador", "operador@invernadero.local", "Operador123!", Rol.Operador)
    ];

    /// <summary>Si ya hay perfiles, la BD ya fue inicializada y no se siembra de nuevo.</summary>
    public static Task<bool> YaInicializadaAsync(InvernaderoDbContext db, CancellationToken ct = default) =>
        db.PerfilesCultivo.AnyAsync(ct);

    /// <summary>Siembra con los usuarios de desarrollo.</summary>
    public static Task SembrarAsync(InvernaderoDbContext db, TimeProvider reloj, CancellationToken ct = default) =>
        SembrarAsync(db, reloj, UsuariosDesarrollo, ct);

    public static async Task SembrarAsync(
        InvernaderoDbContext db, TimeProvider reloj, IReadOnlyList<UsuarioInicial> usuarios, CancellationToken ct = default)
    {
        // Si la BD ya fue inicializada no se duplica nada.
        if (await YaInicializadaAsync(db, ct))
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

        // Usuarios iniciales. La contraseña se guarda con hash (RNF-09).
        var hasher = new PasswordHasher<Usuario>();
        db.Usuarios.AddRange(usuarios.Select(u => CrearUsuario(u.Nombre, u.Correo, u.Contrasena, u.Rol, hasher, ahoraUtc)));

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
