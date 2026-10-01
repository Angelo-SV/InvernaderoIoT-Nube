using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Reglas de negocio de perfiles de cultivo y zonas (M2). Solo lo usa el Administrador (RN-20).
/// Después de cada cambio se recarga la caché, para que aplique desde la siguiente lectura (HU-06.3).
/// </summary>
public class ServicioZonasPerfiles(InvernaderoDbContext db, EstadoZonasCache cache, ServicioEventos eventos)
{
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
