using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Riegos diarios a una hora fija por zona (HU-22, nota N7): crear, activar/desactivar y eliminar.
/// Los ejecuta el SupervisorService. Los usan el Operador y el Administrador.
/// </summary>
public class ServicioRiegosProgramados(InvernaderoDbContext db, ServicioEventos eventos)
{
    public Task<List<RiegoProgramado>> ListarAsync(int zonaId, CancellationToken ct = default) =>
        db.RiegosProgramados.AsNoTracking()
            .Where(r => r.ZonaId == zonaId)
            .OrderBy(r => r.HoraLocal)
            .ToListAsync(ct);

    /// <summary>Programa un riego diario a la hora indicada (hora de Costa Rica) por N minutos (HU-22.1).</summary>
    public async Task<ResultadoOperacion> CrearAsync(
        int zonaId, TimeOnly? horaLocal, int duracionMin, int? usuarioId, CancellationToken ct = default)
    {
        var zona = await db.Zonas.AsNoTracking().SingleOrDefaultAsync(z => z.Id == zonaId, ct);
        if (zona is null)
        {
            return ResultadoOperacion.Falla("La zona no existe.");
        }

        if (horaLocal is null)
        {
            return ResultadoOperacion.Falla("Indique la hora del riego.");
        }

        // Los mismos límites que la duración del riego de un perfil.
        if (duracionMin is < ValidadorPerfil.DuracionRiegoMinima or > ValidadorPerfil.DuracionRiegoMaxima)
        {
            return ResultadoOperacion.Falla(
                $"La duración debe estar entre {ValidadorPerfil.DuracionRiegoMinima} y {ValidadorPerfil.DuracionRiegoMaxima} minutos.");
        }

        var hora = new TimeOnly(horaLocal.Value.Hour, horaLocal.Value.Minute); // sin segundos
        db.RiegosProgramados.Add(new RiegoProgramado { ZonaId = zonaId, HoraLocal = hora, DuracionMin = duracionMin, Activo = true });
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se programó un riego diario a las {hora:HH\\:mm} por {duracionMin} min en {zona.Nombre}.",
            zonaId: zonaId, usuarioId: usuarioId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    public async Task<ResultadoOperacion> CambiarEstadoAsync(
        int zonaId, int programaId, bool activo, int? usuarioId, CancellationToken ct = default)
    {
        var programa = await db.RiegosProgramados.SingleOrDefaultAsync(r => r.Id == programaId && r.ZonaId == zonaId, ct);
        if (programa is null)
        {
            return ResultadoOperacion.Falla("El riego programado no existe.");
        }

        programa.Activo = activo;
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se {(activo ? "activó" : "desactivó")} el riego programado de las {programa.HoraLocal:HH\\:mm}.",
            zonaId: zonaId, usuarioId: usuarioId, ct: ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Elimina un riego programado. Lo que ya se ejecutó sigue en la bitácora.</summary>
    public async Task<ResultadoOperacion> EliminarAsync(int zonaId, int programaId, int? usuarioId, CancellationToken ct = default)
    {
        var programa = await db.RiegosProgramados.SingleOrDefaultAsync(r => r.Id == programaId && r.ZonaId == zonaId, ct);
        if (programa is null)
        {
            return ResultadoOperacion.Falla("El riego programado no existe.");
        }

        db.RiegosProgramados.Remove(programa);
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.CambioConfiguracion,
            $"Se eliminó el riego programado de las {programa.HoraLocal:HH\\:mm}.",
            zonaId: zonaId, usuarioId: usuarioId, ct: ct);
        return ResultadoOperacion.Ok();
    }
}
