using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages.Admin.ZonasPerfiles;

/// <summary>
/// Pantalla "Zonas y perfiles" (spec §7, pantalla 6): tablas de zonas y de perfiles de cultivo.
/// Solo Administrador (RN-20).
/// </summary>
public class IndexModel(InvernaderoDbContext db) : PageModel
{
    /// <summary>Perfil con la cantidad de zonas que lo usan.</summary>
    public record FilaPerfil(PerfilCultivo Perfil, int CantidadZonas);

    public IReadOnlyList<FilaPerfil> Perfiles { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Perfiles = await db.PerfilesCultivo
            .AsNoTracking()
            .OrderBy(p => p.Nombre)
            .Select(p => new FilaPerfil(p, p.Zonas.Count))
            .ToListAsync();
    }
}
