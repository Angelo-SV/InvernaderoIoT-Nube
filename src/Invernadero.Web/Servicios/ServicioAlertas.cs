using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Servicios;

/// <summary>
/// Crea, eleva, cierra y atiende alertas (M7, ESPECIFICACION_TECNICA.md §5.6).
/// - Una sola alerta Activa por zona y variable (o actuador): no se duplican (RF-39, RN-17).
/// - Si una alerta activa empeora, sube de Advertencia a Crítica (nunca baja).
/// - Las de desconexión se cierran solas al volver la conexión (RN-18, RN-19).
/// - Las demás solo se cierran cuando un usuario las atiende (RF-41, RN-18).
/// Cada cambio queda en la bitácora y actualiza el contador del encabezado (RF-42).
/// </summary>
public class ServicioAlertas(
    InvernaderoDbContext db,
    ServicioEventos eventos,
    INotificadorTiempoReal notificador,
    TimeProvider reloj)
{
    public const int LongitudMaximaComentario = 500;
    public const string ComentarioCierreAutomatico = "Cerrada automáticamente al restablecerse la conexión";

    /// <summary>
    /// Alertas por valores fuera de rango de una lectura (RF-36). Se llama con cada lectura válida,
    /// también en modo Manual (RN-11).
    /// </summary>
    public async Task RegistrarFueraDeRangoAsync(
        int zonaId, string zonaNombre, IReadOnlyList<AlertaEvaluada> evaluadas, CancellationToken ct = default)
    {
        if (evaluadas.Count == 0)
        {
            return;
        }

        var activas = await db.Alertas
            .Where(a => a.ZonaId == zonaId && a.Estado == EstadoAlerta.Activa && a.Tipo == TipoAlerta.FueraDeRango)
            .ToListAsync(ct);

        var huboCambios = false;
        foreach (var evaluada in evaluadas)
        {
            var existente = activas.FirstOrDefault(a => a.Variable == evaluada.Variable);

            if (existente is null)
            {
                // Alerta nueva.
                var alerta = NuevaAlerta(zonaId, TipoAlerta.FueraDeRango, evaluada.Severidad, evaluada.Mensaje);
                alerta.Variable = evaluada.Variable;
                alerta.ValorObservado = evaluada.Valor;
                alerta.Umbral = evaluada.Umbral;
                db.Alertas.Add(alerta);
                await db.SaveChangesAsync(ct);
                activas.Add(alerta);

                await eventos.RegistrarAsync(TipoEvento.AlertaGenerada,
                    $"Nueva alerta {TextosInterfaz.Severidad(evaluada.Severidad)}: {evaluada.Mensaje}.", zonaId: zonaId, ct: ct);
                huboCambios = true;
            }
            else if (evaluada.Severidad > existente.Severidad)
            {
                // Ya había una alerta activa, pero ahora es más grave: se eleva la misma (RN-17).
                existente.Severidad = evaluada.Severidad;
                existente.ValorObservado = evaluada.Valor;
                existente.Umbral = evaluada.Umbral;
                existente.Mensaje = evaluada.Mensaje;
                await db.SaveChangesAsync(ct);

                await eventos.RegistrarAsync(TipoEvento.AlertaGenerada,
                    $"Alerta elevada a {TextosInterfaz.Severidad(evaluada.Severidad)}: {evaluada.Mensaje}.", zonaId: zonaId, ct: ct);
                huboCambios = true;
            }
            // Si ya existe con la misma severidad (o menor), no se hace nada: sin duplicados.
        }

        if (huboCambios)
        {
            await NotificarTotalAsync(ct);
        }
    }

    /// <summary>Alerta Crítica cuando una zona queda desconectada (RF-37, RN-19, HU-16.1).</summary>
    public async Task RegistrarDesconexionAsync(int zonaId, string zonaNombre, int segundos, CancellationToken ct = default)
    {
        var yaExiste = await db.Alertas.AnyAsync(a =>
            a.ZonaId == zonaId && a.Estado == EstadoAlerta.Activa && a.Tipo == TipoAlerta.Desconexion, ct);
        if (yaExiste)
        {
            return;
        }

        var mensaje = $"{zonaNombre} sin lecturas por {segundos} s";
        db.Alertas.Add(NuevaAlerta(zonaId, TipoAlerta.Desconexion, Severidad.Critica, mensaje));
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.AlertaGenerada, $"Nueva alerta Crítica: {mensaje}.", zonaId: zonaId, ct: ct);
        await NotificarTotalAsync(ct);
    }

    /// <summary>Al volver la conexión, la alerta de desconexión se cierra sola (RN-18, RN-19, HU-16.2).</summary>
    public async Task CerrarDesconexionAsync(int zonaId, CancellationToken ct = default)
    {
        var abiertas = await db.Alertas
            .Where(a => a.ZonaId == zonaId && a.Estado == EstadoAlerta.Activa && a.Tipo == TipoAlerta.Desconexion)
            .ToListAsync(ct);
        if (abiertas.Count == 0)
        {
            return;
        }

        var ahoraUtc = reloj.GetUtcNow().UtcDateTime;
        foreach (var alerta in abiertas)
        {
            alerta.Estado = EstadoAlerta.Atendida;
            alerta.FechaAtencionUtc = ahoraUtc;
            alerta.Comentario = ComentarioCierreAutomatico;
        }
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.AlertaAtendida,
            "Alerta de desconexión cerrada automáticamente: la zona volvió a estar en línea.", zonaId: zonaId, ct: ct);
        await NotificarTotalAsync(ct);
    }

    /// <summary>Alerta de Advertencia cuando el dispositivo no confirma un comando (RF-38).</summary>
    public async Task RegistrarComandoNoConfirmadoAsync(
        int zonaId, TipoActuador actuador, string mensaje, CancellationToken ct = default)
    {
        var yaExiste = await db.Alertas.AnyAsync(a =>
            a.ZonaId == zonaId && a.Estado == EstadoAlerta.Activa
            && a.Tipo == TipoAlerta.ComandoNoConfirmado && a.Actuador == actuador, ct);
        if (yaExiste)
        {
            return;
        }

        var alerta = NuevaAlerta(zonaId, TipoAlerta.ComandoNoConfirmado, Severidad.Advertencia, mensaje);
        alerta.Actuador = actuador;
        db.Alertas.Add(alerta);
        await db.SaveChangesAsync(ct);

        await eventos.RegistrarAsync(TipoEvento.AlertaGenerada, $"Nueva alerta Advertencia: {mensaje}", zonaId: zonaId, ct: ct);
        await NotificarTotalAsync(ct);
    }

    /// <summary>
    /// Un usuario marca la alerta como atendida, con comentario opcional (RF-41, HU-18).
    /// Queda registrado quién la atendió y cuándo (HU-18.3).
    /// </summary>
    public async Task<ResultadoOperacion> AtenderAsync(int alertaId, int usuarioId, string? comentario, CancellationToken ct = default)
    {
        comentario = string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim();
        if (comentario?.Length > LongitudMaximaComentario)
        {
            return ResultadoOperacion.Falla($"El comentario admite hasta {LongitudMaximaComentario} caracteres.", "Comentario");
        }

        var alerta = await db.Alertas.SingleOrDefaultAsync(a => a.Id == alertaId, ct);
        if (alerta is null)
        {
            return ResultadoOperacion.Falla("La alerta no existe.");
        }

        if (alerta.Estado == EstadoAlerta.Atendida)
        {
            return ResultadoOperacion.Falla("La alerta ya fue atendida.");
        }

        alerta.Estado = EstadoAlerta.Atendida;
        alerta.FechaAtencionUtc = reloj.GetUtcNow().UtcDateTime;
        alerta.AtendidaPorUsuarioId = usuarioId;
        alerta.Comentario = comentario;
        await db.SaveChangesAsync(ct);

        var usuario = await db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.Nombre).FirstOrDefaultAsync(ct) ?? "Usuario";
        await eventos.RegistrarAsync(TipoEvento.AlertaAtendida,
            $"{usuario} atendió la alerta: {alerta.Mensaje}" + (comentario is null ? "." : $" (comentario: {comentario})"),
            zonaId: alerta.ZonaId, usuarioId: usuarioId, ct: ct);
        await NotificarTotalAsync(ct);
        return ResultadoOperacion.Ok();
    }

    /// <summary>Número de alertas activas, para el encabezado (RF-42).</summary>
    public Task<int> ContarActivasAsync(CancellationToken ct = default) =>
        db.Alertas.CountAsync(a => a.Estado == EstadoAlerta.Activa, ct);

    private Alerta NuevaAlerta(int zonaId, TipoAlerta tipo, Severidad severidad, string mensaje) => new()
    {
        ZonaId = zonaId,
        Tipo = tipo,
        Severidad = severidad,
        Estado = EstadoAlerta.Activa,
        Mensaje = mensaje.Length > 300 ? mensaje[..300] : mensaje,
        FechaCreacionUtc = reloj.GetUtcNow().UtcDateTime
    };

    private async Task NotificarTotalAsync(CancellationToken ct) =>
        await notificador.AlertasActivasAsync(await ContarActivasAsync(ct), ct);
}
