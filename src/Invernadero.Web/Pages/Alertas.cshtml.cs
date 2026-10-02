using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages;

/// <summary>
/// Pantalla de alertas (spec §7, pantalla 4): lista con filtros y botón "Atender" (RF-40, RF-41, HU-17, HU-18).
/// La pueden usar todos los roles; el Operador atiende alertas (RN-20).
/// </summary>
public class AlertasModel(InvernaderoDbContext db, ServicioAlertas servicio, HoraCostaRica hora) : PageModel
{
    public const int MaximoFilas = 200;

    /// <summary>Una fila de la tabla, con los textos ya listos para mostrar.</summary>
    public record FilaAlerta(
        int Id,
        string Zona,
        TipoAlerta Tipo,
        string QueMide,
        string? Valor,
        string? Umbral,
        Severidad Severidad,
        EstadoAlerta Estado,
        string Mensaje,
        string Fecha,
        string? AtendidaPor,
        string? FechaAtencion,
        string? Comentario);

    // ---------- Filtros (vienen en la dirección, ?ZonaId=..&Estado=..&Desde=..&Hasta=..) ----------

    [BindProperty(SupportsGet = true)]
    public int? ZonaId { get; set; }

    /// <summary>"Activa" (por defecto), "Atendida" o "Todas".</summary>
    [BindProperty(SupportsGet = true)]
    public string Estado { get; set; } = "Activa";

    [BindProperty(SupportsGet = true)]
    public DateOnly? Desde { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateOnly? Hasta { get; set; }

    public IReadOnlyList<FilaAlerta> Filas { get; private set; } = [];

    public IReadOnlyList<SelectListItem> Zonas { get; private set; } = [];

    public bool HayMasDeLasMostradas { get; private set; }

    public string? ErrorFiltro { get; private set; }

    public async Task OnGetAsync()
    {
        Zonas = await db.Zonas.AsNoTracking()
            .OrderBy(z => z.Nombre)
            .Select(z => new SelectListItem(z.Nombre, z.Id.ToString()))
            .ToListAsync();

        if (Desde is not null && Hasta is not null && Desde > Hasta)
        {
            ErrorFiltro = "La fecha \"desde\" no puede ser posterior a la fecha \"hasta\".";
            return;
        }

        var consulta = db.Alertas.AsNoTracking();

        if (ZonaId is not null)
        {
            consulta = consulta.Where(a => a.ZonaId == ZonaId);
        }

        if (Estado == "Activa")
        {
            consulta = consulta.Where(a => a.Estado == EstadoAlerta.Activa);
        }
        else if (Estado == "Atendida")
        {
            consulta = consulta.Where(a => a.Estado == EstadoAlerta.Atendida);
        }
        else
        {
            Estado = "Todas";
        }

        // Las fechas del filtro son días completos en hora de Costa Rica (RNF-19).
        if (Desde is not null)
        {
            var desdeUtc = hora.InicioDelDiaEnUtc(Desde.Value);
            consulta = consulta.Where(a => a.FechaCreacionUtc >= desdeUtc);
        }
        if (Hasta is not null)
        {
            var hastaUtc = hora.InicioDelDiaEnUtc(Hasta.Value.AddDays(1));
            consulta = consulta.Where(a => a.FechaCreacionUtc < hastaUtc);
        }

        var alertas = await (
                from a in consulta
                join z in db.Zonas on a.ZonaId equals z.Id
                join u in db.Usuarios on a.AtendidaPorUsuarioId equals u.Id into usuarios
                from u in usuarios.DefaultIfEmpty()
                orderby a.FechaCreacionUtc descending, a.Id descending
                select new { Alerta = a, Zona = z.Nombre, Usuario = u == null ? null : u.Nombre })
            .Take(MaximoFilas + 1)
            .ToListAsync();

        HayMasDeLasMostradas = alertas.Count > MaximoFilas;
        Filas = alertas.Take(MaximoFilas).Select(x => CrearFila(x.Alerta, x.Zona, x.Usuario)).ToList();
    }

    /// <summary>Marca una alerta como atendida con comentario opcional (RF-41, HU-18.2).</summary>
    public async Task<IActionResult> OnPostAtenderAsync(int alertaId, string? comentario)
    {
        var resultado = await servicio.AtenderAsync(alertaId, User.ObtenerUsuarioId() ?? 0, comentario);
        if (resultado.Exito)
        {
            TempData["Mensaje"] = "Alerta atendida.";
        }
        else
        {
            TempData["Error"] = resultado.Error;
        }

        // Se vuelve a la lista con los mismos filtros.
        return RedirectToPage(new { ZonaId, Estado, Desde, Hasta });
    }

    private FilaAlerta CrearFila(Alerta a, string zona, string? usuario)
    {
        var queMide = a.Variable is { } v ? TextosInterfaz.Variable(v)
            : a.Actuador is { } act ? TextosInterfaz.Actuador(act)
            : "—";
        var unidad = a.Variable is { } variable ? " " + TextosInterfaz.Unidad(variable) : "";

        return new FilaAlerta(
            a.Id,
            zona,
            a.Tipo,
            queMide,
            a.ValorObservado is { } valor ? valor.ToString("#,0.#") + unidad : null,
            a.Umbral is { } umbral ? umbral.ToString("#,0.#") + unidad : null,
            a.Severidad,
            a.Estado,
            a.Mensaje,
            hora.Formatear(a.FechaCreacionUtc),
            a.Estado == EstadoAlerta.Atendida ? usuario ?? "Sistema" : null,
            a.FechaAtencionUtc is { } atencion ? hora.Formatear(atencion) : null,
            a.Comentario);
    }
}
