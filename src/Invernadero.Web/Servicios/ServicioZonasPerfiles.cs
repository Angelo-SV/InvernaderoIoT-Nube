using System.Text.RegularExpressions;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>Datos de una zona que llegan desde el formulario de Admin.</summary>
public record DatosZona(string Nombre, string? Descripcion, string DispositivoId, int PerfilCultivoId, double CaudalLitrosPorMinuto);

/// <summary>
/// Reglas de negocio de perfiles de cultivo y zonas (M2). Solo lo usa el Administrador (RN-20).
/// Después de cada cambio se recarga la caché, para que aplique desde la siguiente lectura (HU-06.3).
/// </summary>
public partial class ServicioZonasPerfiles(
    InvernaderoDbContext db,
    EstadoZonasCache cache,
    ServicioEventos eventos,
    TimeProvider reloj)
{
    public const double CaudalMaximo = 100;

    // ---------------- Zonas (RF-06, RF-07, RF-08, RF-11, RN-01) ----------------

    /// <summary>Crea una zona activa, en modo Automático y con sus 3 actuadores apagados.</summary>
    public async Task<ResultadoOperacion> CrearZonaAsync(DatosZona datos, int? actorId, CancellationToken ct = default)
    {
        var error = await ValidarZonaAsync(datos, idExistente: null, ct);
        if (error is not null)
        {
            return error;
        }

        var ahoraUtc = reloj.GetUtcNow().UtcDateTime;
        var zona = new Zona
        {
            Modo = ModoZona.Automatico,
            Activa = true,
            Actuadores = Enum.GetValues<TipoActuador>()
                .Select(tipo => new Actuador { Tipo = tipo, Encendido = false, UltimoCambioUtc = ahoraUtc })
                .ToList()
        };
        CopiarZona(datos, zona);
        db.Zonas.Add(zona);
        await db.SaveChangesAsync(ct);

        await cache.RecargarZonaAsync(db, zona.Id, ct);
        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se creó la zona {zona.Nombre} (dispositivo {zona.DispositivoId}).", zonaId: zona.Id, usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Edita los datos de una zona y su perfil asignado (RF-07, RF-11).</summary>
    public async Task<ResultadoOperacion> EditarZonaAsync(int id, DatosZona datos, int? actorId, CancellationToken ct = default)
    {
        var zona = await db.Zonas.SingleOrDefaultAsync(z => z.Id == id, ct);
        if (zona is null)
        {
            return ResultadoOperacion.Falla("La zona no existe.");
        }

        var error = await ValidarZonaAsync(datos, idExistente: id, ct);
        if (error is not null)
        {
            return error;
        }

        CopiarZona(datos, zona);
        await db.SaveChangesAsync(ct);

        await cache.RecargarZonaAsync(db, zona.Id, ct);
        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se editó la zona {zona.Nombre} (dispositivo {zona.DispositivoId}).", zonaId: zona.Id, usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Activa o desactiva una zona. Una zona inactiva no se muestra ni se evalúa (RF-08).</summary>
    public async Task<ResultadoOperacion> CambiarEstadoZonaAsync(int id, bool activa, int? actorId, CancellationToken ct = default)
    {
        var zona = await db.Zonas.SingleOrDefaultAsync(z => z.Id == id, ct);
        if (zona is null)
        {
            return ResultadoOperacion.Falla("La zona no existe.");
        }

        if (zona.Activa == activa)
        {
            return ResultadoOperacion.Ok();
        }

        zona.Activa = activa;
        await db.SaveChangesAsync(ct);

        await cache.RecargarZonaAsync(db, zona.Id, ct);
        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se {(activa ? "activó" : "desactivó")} la zona {zona.Nombre}.", zonaId: zona.Id, usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    private async Task<ResultadoOperacion?> ValidarZonaAsync(DatosZona datos, int? idExistente, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre) || datos.Nombre.Trim().Length > 50)
        {
            return ResultadoOperacion.Falla("El nombre es obligatorio (hasta 50 caracteres).", nameof(DatosZona.Nombre));
        }

        if (datos.Descripcion?.Trim().Length > 200)
        {
            return ResultadoOperacion.Falla("La descripción admite hasta 200 caracteres.", nameof(DatosZona.Descripcion));
        }

        // El identificador viaja dentro de los topics MQTT, así que no puede tener espacios ni "/", "+" o "#".
        var dispositivo = datos.DispositivoId?.Trim() ?? "";
        if (dispositivo.Length is 0 or > 50 || !DispositivoValidoRegex().IsMatch(dispositivo))
        {
            return ResultadoOperacion.Falla(
                "El identificador del dispositivo es obligatorio (hasta 50 caracteres: letras, números, guion o guion bajo).",
                nameof(DatosZona.DispositivoId));
        }

        if (!await db.PerfilesCultivo.AnyAsync(p => p.Id == datos.PerfilCultivoId, ct))
        {
            return ResultadoOperacion.Falla("Seleccione un perfil de cultivo.", nameof(DatosZona.PerfilCultivoId));
        }

        if (datos.CaudalLitrosPorMinuto is <= 0 or > CaudalMaximo)
        {
            return ResultadoOperacion.Falla($"El caudal debe ser mayor que 0 y hasta {CaudalMaximo} L/min.",
                nameof(DatosZona.CaudalLitrosPorMinuto));
        }

        // Nombre e identificador de dispositivo únicos (HU-05.1).
        var nombre = datos.Nombre.Trim().ToLower();
        if (await db.Zonas.AnyAsync(z => z.Nombre.ToLower() == nombre && z.Id != idExistente, ct))
        {
            return ResultadoOperacion.Falla("Ya existe una zona con ese nombre.", nameof(DatosZona.Nombre));
        }

        var dispositivoMinusculas = dispositivo.ToLower();
        if (await db.Zonas.AnyAsync(z => z.DispositivoId.ToLower() == dispositivoMinusculas && z.Id != idExistente, ct))
        {
            return ResultadoOperacion.Falla("Ya existe una zona con ese dispositivo.", nameof(DatosZona.DispositivoId));
        }

        return null;
    }

    private static void CopiarZona(DatosZona datos, Zona zona)
    {
        zona.Nombre = datos.Nombre.Trim();
        zona.Descripcion = string.IsNullOrWhiteSpace(datos.Descripcion) ? null : datos.Descripcion.Trim();
        zona.DispositivoId = datos.DispositivoId.Trim();
        zona.PerfilCultivoId = datos.PerfilCultivoId;
        zona.CaudalLitrosPorMinuto = datos.CaudalLitrosPorMinuto;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex DispositivoValidoRegex();

    // ---------------- Perfiles de cultivo (RF-09, RF-10, RF-12, RN-02, RN-03) ----------------

    public async Task<ResultadoOperacion> CrearPerfilAsync(PerfilCultivo datos, int? actorId, CancellationToken ct = default)
    {
        var error = await ValidarPerfilAsync(datos, idExistente: null, ct);
        if (error is not null)
        {
            return error;
        }

        var perfil = new PerfilCultivo();
        CopiarPerfil(datos, perfil);
        db.PerfilesCultivo.Add(perfil);
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion, $"Se creó el perfil de cultivo {perfil.Nombre}.",
            usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    public async Task<ResultadoOperacion> EditarPerfilAsync(int id, PerfilCultivo datos, int? actorId, CancellationToken ct = default)
    {
        var perfil = await db.PerfilesCultivo.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (perfil is null)
        {
            return ResultadoOperacion.Falla("El perfil no existe.");
        }

        var error = await ValidarPerfilAsync(datos, idExistente: id, ct);
        if (error is not null)
        {
            return error;
        }

        CopiarPerfil(datos, perfil);
        await db.SaveChangesAsync(ct);

        // Las zonas que usan este perfil toman los nuevos rangos desde la siguiente lectura (HU-06.3).
        var zonasConPerfil = await db.Zonas.Where(z => z.PerfilCultivoId == id).Select(z => z.Id).ToListAsync(ct);
        foreach (var zonaId in zonasConPerfil)
        {
            await cache.RecargarZonaAsync(db, zonaId, ct);
        }

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion, $"Se editó el perfil de cultivo {perfil.Nombre}.",
            usuarioId: actorId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    private async Task<ResultadoOperacion?> ValidarPerfilAsync(PerfilCultivo datos, int? idExistente, CancellationToken ct)
    {
        var primerError = ValidadorPerfil.Validar(datos).FirstOrDefault();
        if (primerError is not null)
        {
            return ResultadoOperacion.Falla(primerError.Mensaje, primerError.Campo);
        }

        var nombre = datos.Nombre.Trim().ToLower();
        if (await db.PerfilesCultivo.AnyAsync(p => p.Nombre.ToLower() == nombre && p.Id != idExistente, ct))
        {
            return ResultadoOperacion.Falla("Ya existe un perfil con ese nombre.", nameof(PerfilCultivo.Nombre));
        }

        return null;
    }

    private static void CopiarPerfil(PerfilCultivo origen, PerfilCultivo destino)
    {
        destino.Nombre = origen.Nombre.Trim();
        destino.TempMin = origen.TempMin;
        destino.TempMax = origen.TempMax;
        destino.HumAireMin = origen.HumAireMin;
        destino.HumAireMax = origen.HumAireMax;
        destino.HumSueloMin = origen.HumSueloMin;
        destino.HumSueloMax = origen.HumSueloMax;
        destino.LuzMin = origen.LuzMin;
        destino.LuzMax = origen.LuzMax;
        destino.DuracionRiegoMin = origen.DuracionRiegoMin;
        destino.EsperaRiegoMin = origen.EsperaRiegoMin;
    }
}
