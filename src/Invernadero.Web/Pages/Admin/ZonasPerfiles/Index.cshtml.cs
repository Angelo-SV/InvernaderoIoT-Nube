using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages.Admin.ZonasPerfiles;

/// <summary>
/// Pantalla "Zonas y perfiles" (spec §7, pantalla 6): tablas de zonas y de perfiles de cultivo,
/// con activar/desactivar zona (RF-08). Solo Administrador (RN-20).
/// </summary>
public class IndexModel(InvernaderoDbContext db, ServicioZonasPerfiles servicio) : PageModel
{
    /// <summary>Perfil con la cantidad de zonas que lo usan.</summary>
    public record FilaPerfil(PerfilCultivo Perfil, int CantidadZonas);

    public IReadOnlyList<Zona> Zonas { get; private set; } = [];

    public IReadOnlyList<FilaPerfil> Perfiles { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Zonas = await db.Zonas
            .AsNoTracking()
            .Include(z => z.PerfilCultivo)
            .OrderBy(z => z.Nombre)
            .ToListAsync();

        Perfiles = await db.PerfilesCultivo
            .AsNoTracking()
            .OrderBy(p => p.Nombre)
            .Select(p => new FilaPerfil(p, p.Zonas.Count))
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostCambiarEstadoZonaAsync(int id, bool activa)
    {
        var resultado = await servicio.CambiarEstadoZonaAsync(id, activa, User.ObtenerUsuarioId());
        if (resultado.Exito)
        {
            TempData["Mensaje"] = activa ? "Zona activada." : "Zona desactivada: ya no se muestra ni se evalúa.";
        }
        else
        {
            TempData["Error"] = resultado.Error;
        }
        return RedirectToPage();
    }
}
