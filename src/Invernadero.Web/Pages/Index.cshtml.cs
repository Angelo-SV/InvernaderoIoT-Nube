using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages;

/// <summary>
/// Panel principal (spec §7, pantalla 2): una tarjeta por zona activa y los últimos 10 eventos
/// (RF-20, RF-24, HU-08). Las tarjetas se leen de la caché en memoria, no de la base de datos,
/// para que la página cargue rápido (RNF-04). Después, panel.js las actualiza en tiempo real (RF-21).
/// </summary>
public class IndexModel(EstadoZonasCache cache, ConsultaEventos consultaEventos) : PageModel
{
    public const int CantidadEventos = 10;

    public IReadOnlyList<InstantaneaZona> Zonas { get; private set; } = [];

    public IReadOnlyList<FilaEvento> UltimosEventos { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Zonas = cache.ObtenerInstantaneas();
        UltimosEventos = await consultaEventos.UltimosAsync(CantidadEventos);
    }
}
