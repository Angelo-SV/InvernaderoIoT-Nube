using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Registra eventos en la bitácora (tabla EventoSistema, nota N4; RN-05 y RN-10).
/// En la Fase 3 también enviará cada evento al navegador en tiempo real.
/// </summary>
public class ServicioEventos(InvernaderoDbContext db, TimeProvider reloj)
{
    /// <param name="usuarioId">Usuario que hizo la acción; null significa "Sistema".</param>
    public async Task RegistrarAsync(
        TipoEvento tipo,
        string descripcion,
        int? zonaId = null,
        int? usuarioId = null,
        TipoActuador? actuador = null,
        string? accion = null,
        string? regla = null,
        double? valor = null,
        CancellationToken ct = default)
    {
        db.EventosSistema.Add(new EventoSistema
        {
            FechaUtc = reloj.GetUtcNow().UtcDateTime,
            Tipo = tipo,
            Descripcion = descripcion.Length > 300 ? descripcion[..300] : descripcion,
            ZonaId = zonaId,
            UsuarioId = usuarioId,
            Actuador = actuador,
            Accion = accion,
            Regla = regla,
            ValorObservado = valor
        });
        await db.SaveChangesAsync(ct);
    }
}
