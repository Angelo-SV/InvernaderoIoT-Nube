using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace Invernadero.Web.Pages.Zonas;

/// <summary>
/// Detalle de una zona (spec §7, pantalla 3; RF-23, RF-25, HU-09): tarjeta en tiempo real,
/// datos del perfil, últimos eventos de la zona y 4 gráficas de las últimas 24 horas.
/// Los controles de actuadores y modo vienen de PaginaConControles (HU-09.2); los riegos programados
/// se agregan en la Fase 6.
/// </summary>
public class DetalleModel(
    EstadoZonasCache cache,
    ConsultaEventos consultaEventos,
    ServicioHistorial historial,
    HoraCostaRica hora,
    ServicioComandos comandos) : PaginaConControles(comandos)
{
    public const int CantidadEventos = 20;

    public InstantaneaZona Zona { get; private set; } = null!;

    public IReadOnlyList<FilaEvento> Eventos { get; private set; } = [];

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
        return Page();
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
