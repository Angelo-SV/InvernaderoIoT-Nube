using System.Text.Json;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages;

/// <summary>
/// Pantalla de reportes (spec §7, pantalla 5), para todos los roles:
/// - pestaña Historial: una variable de una zona por rango de fechas, en gráfica (RF-43, RF-25, HU-19);
/// - pestaña Resumen: por zona y periodo, promedio/mínimo/máximo, minutos de riego, alertas
///   y litros estimados (RF-44, RF-45, HU-20, HU-23).
/// La exportación CSV es solo para el Administrador (RF-43, nota N2).
/// </summary>
public class ReportesModel(
    InvernaderoDbContext db,
    ServicioReportes reportes,
    HoraCostaRica hora,
    TimeProvider reloj) : PageModel
{
    // ---------- Filtros (en la dirección: ?Pestana=..&ZonaId=..&Variable=..&Desde=..&Hasta=..) ----------

    /// <summary>"Historial" (por defecto) o "Resumen".</summary>
    [BindProperty(SupportsGet = true)]
    public string Pestana { get; set; } = "Historial";

    [BindProperty(SupportsGet = true)]
    public int? ZonaId { get; set; }

    [BindProperty(SupportsGet = true)]
    public Variable Variable { get; set; } = Variable.Temperatura;

    [BindProperty(SupportsGet = true)]
    public DateOnly? Desde { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? Hasta { get; set; }

    // ---------- Resultados ----------

    public IReadOnlyList<SelectListItem> Zonas { get; private set; } = [];

    public IReadOnlyList<SelectListItem> Variables { get; } = Enum.GetValues<Variable>()
        .Select(v => new SelectListItem(TextosInterfaz.Variable(v), v.ToString()))
        .ToList();

    public string? Error { get; private set; }

    public ResultadoHistorial? Historial { get; private set; }

    /// <summary>Datos de la gráfica del historial en JSON (los lee reportes.js).</summary>
    public string? DatosGraficaJson { get; private set; }

    public IReadOnlyList<FilaResumen> Resumen { get; private set; } = [];

    public bool EsResumen => Pestana == "Resumen";

    public async Task OnGetAsync()
    {
        var hoy = DateOnly.FromDateTime(hora.DesdeUtc(reloj.GetUtcNow().UtcDateTime));

        Zonas = await db.Zonas.AsNoTracking()
            .OrderBy(z => z.Nombre)
            .Select(z => new SelectListItem(z.Activa ? z.Nombre : z.Nombre + " (inactiva)", z.Id.ToString()))
            .ToListAsync();

        if (EsResumen)
        {
            // Por defecto, los últimos 7 días.
            Desde ??= hoy.AddDays(-6);
            Hasta ??= hoy;
            Error = ServicioReportes.ValidarRango(Desde.Value, Hasta.Value);
            if (Error is null)
            {
                Resumen = await reportes.ResumenAsync(Desde.Value, Hasta.Value);
            }
            return;
        }

        // Historial: por defecto, ayer y hoy, en la primera zona.
        Pestana = "Historial";
        Desde ??= hoy.AddDays(-1);
        Hasta ??= hoy;
        ZonaId ??= Zonas.Count > 0 ? int.Parse(Zonas[0].Value) : null;

        Error = ServicioReportes.ValidarRango(Desde.Value, Hasta.Value);
        if (Error is not null || ZonaId is null)
        {
            return;
        }

        Historial = await reportes.HistorialAsync(ZonaId.Value, Variable, Desde.Value, Hasta.Value);
        if (Historial is null)
        {
            Error = "La zona no existe.";
            return;
        }

        // System.Text.Json escapa < y > por defecto, así que es seguro ponerlo dentro de un <script>.
        DatosGraficaJson = JsonSerializer.Serialize(new
        {
            etiquetas = Historial.Etiquetas,
            serie = Historial.Serie,
            minimo = Historial.MinimoPerfil,
            maximo = Historial.MaximoPerfil
        });
    }

    /// <summary>
    /// Descarga las lecturas del historial en CSV (RF-43, nota N2). Solo para el Administrador:
    /// el rol se valida aquí, en el servidor, aunque el botón ya esté oculto para el Operador (RNF-11).
    /// </summary>
    public async Task<IActionResult> OnGetCsvAsync(CancellationToken ct)
    {
        if (!User.IsInRole(nameof(Rol.Administrador)))
        {
            return Forbid(); // la cookie lo envía a /AccesoDenegado (403)
        }

        var zona = ZonaId is null ? null : await db.Zonas.AsNoTracking().SingleOrDefaultAsync(z => z.Id == ZonaId, ct);
        var error = zona is null ? "Elija una zona." : Desde is null || Hasta is null ? "Elija el rango de fechas."
            : ServicioReportes.ValidarRango(Desde.Value, Hasta.Value);
        if (error is not null)
        {
            TempData["Error"] = error;
            return RedirectToPage(new { Pestana = "Historial", ZonaId, Variable, Desde, Hasta });
        }

        var nombreArchivo = $"historial-{zona!.DispositivoId}-{Desde:yyyy-MM-dd}-a-{Hasta:yyyy-MM-dd}.csv";
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = $"attachment; filename=\"{nombreArchivo}\"";
        await reportes.EscribirCsvAsync(zona.Id, Desde!.Value, Hasta!.Value, Response.Body, ct);
        return new EmptyResult();
    }

    /// <summary>Formatea una estadística: "22.1 / 20 / 24" o "—" si no hubo lecturas.</summary>
    public static string Formato(EstadisticaVariable e, string numeros = "0.#") =>
        e.Promedio is null ? "—" : $"{e.Promedio.Value.ToString(numeros)} / {e.Minimo!.Value.ToString(numeros)} / {e.Maximo!.Value.ToString(numeros)}";
}
