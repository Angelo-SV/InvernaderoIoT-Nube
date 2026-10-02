using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace Invernadero.Web.Pages.Zonas;

/// <summary>
/// Detalle de una zona (spec §7, pantalla 3; RF-23, RF-25, HU-09): tarjeta en tiempo real,
/// datos del perfil, últimos eventos de la zona y 4 gráficas de las últimas 24 horas.
/// Los controles de actuadores y modo vienen de PaginaConControles (HU-09.2).
/// También administra los riegos programados de la zona (HU-22, nota N7).
/// </summary>
public class DetalleModel(
    EstadoZonasCache cache,
    ConsultaEventos consultaEventos,
    ServicioHistorial historial,
    ServicioRiegosProgramados riegosProgramados,
    HoraCostaRica hora,
    ServicioComandos comandos) : PaginaConControles(comandos)
{
    public const int CantidadEventos = 20;

    public InstantaneaZona Zona { get; private set; } = null!;

    public IReadOnlyList<FilaEvento> Eventos { get; private set; } = [];

    public IReadOnlyList<RiegoProgramado> RiegosProgramados { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int id)
    {
        // Solo zonas activas: una zona inactiva no se muestra (RF-08).
        var zona = cache.ObtenerInstantanea(id);
        if (zona is null)
        {
            return NotFound();
        }

        Zona = zona;
        Eventos = await consultaEventos.UltimosAsync(CantidadEventos, id);
        RiegosProgramados = await riegosProgramados.ListarAsync(id);
        return Page();
    }

    // ---------------- Riegos programados (HU-22) ----------------

    /// <summary>Agrega un riego diario a la hora indicada (hora de Costa Rica).</summary>
    public async Task<IActionResult> OnPostAgregarRiegoAsync(int id, TimeOnly? hora, int duracion) =>
        Volver(await riegosProgramados.CrearAsync(id, hora, duracion, User.ObtenerUsuarioId()), "Riego programado agregado.");

    public async Task<IActionResult> OnPostEstadoRiegoAsync(int id, int programaId, bool activo) =>
        Volver(await riegosProgramados.CambiarEstadoAsync(id, programaId, activo, User.ObtenerUsuarioId()),
            activo ? "Riego programado activado." : "Riego programado desactivado.");

    public async Task<IActionResult> OnPostEliminarRiegoAsync(int id, int programaId) =>
        Volver(await riegosProgramados.EliminarAsync(id, programaId, User.ObtenerUsuarioId()), "Riego programado eliminado.");

    /// <summary>Vuelve al Detalle con el mensaje de éxito o de error.</summary>
    private RedirectToPageResult Volver(ResultadoOperacion resultado, string mensajeExito)
    {
        TempData[resultado.Exito ? "Mensaje" : "Error"] = resultado.Exito ? mensajeExito : resultado.Error;
        return RedirectToPage(new { id = RouteData.Values["id"] });
    }

    /// <summary>
    /// Datos de las gráficas en JSON (lo pide zona.js): etiquetas en hora de Costa Rica,
    /// promedios cada 5 min de las 4 variables y los límites del perfil para las líneas punteadas.
    /// </summary>
    public async Task<IActionResult> OnGetDatosAsync(int id)
    {
        var zona = cache.ObtenerInstantanea(id);
        if (zona is null)
        {
            return NotFound();
        }

        var puntos = await historial.Ultimas24HorasAsync(id);
        var p = zona.Perfil;

        return new JsonResult(new
        {
            etiquetas = puntos.Select(x => hora.DesdeUtc(x.InicioUtc).ToString("HH:mm")),
            temperatura = puntos.Select(x => x.Temperatura),
            humedadAire = puntos.Select(x => x.HumedadAire),
            humedadSuelo = puntos.Select(x => x.HumedadSuelo),
            luz = puntos.Select(x => x.Luz),
            perfil = new
            {
                temperatura = new { min = p.TempMin, max = p.TempMax },
                humedadAire = new { min = p.HumAireMin, max = p.HumAireMax },
                humedadSuelo = new { min = p.HumSueloMin, max = p.HumSueloMax },
                luz = new { min = p.LuzMin, max = p.LuzMax }
            }
        });
    }
}
