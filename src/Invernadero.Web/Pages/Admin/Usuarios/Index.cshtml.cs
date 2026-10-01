using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages.Admin.Usuarios;

/// <summary>
/// Lista de usuarios con activar/desactivar (RF-03, RF-04, HU-03, HU-04).
/// Solo Administrador: la carpeta /Admin está protegida en el servidor (RN-20, RNF-11).
/// </summary>
public class IndexModel(InvernaderoDbContext db, ServicioUsuarios servicio, HoraCostaRica hora) : PageModel
{
    public IReadOnlyList<Usuario> Usuarios { get; private set; } = [];

    public HoraCostaRica Hora => hora;

    public async Task OnGetAsync()
    {
        Usuarios = await db.Usuarios.AsNoTracking().OrderBy(u => u.Nombre).ToListAsync();
    }

    public async Task<IActionResult> OnPostCambiarEstadoAsync(int id, bool activo)
    {
        var resultado = await servicio.CambiarEstadoAsync(id, activo, User.ObtenerUsuarioId());
        if (resultado.Exito)
        {
            TempData["Mensaje"] = activo ? "Usuario activado." : "Usuario desactivado.";
        }
        else
        {
            TempData["Error"] = resultado.Error;
        }
        return RedirectToPage();
    }
}
