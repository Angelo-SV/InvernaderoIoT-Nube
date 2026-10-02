using System.ComponentModel.DataAnnotations;
using Invernadero.Web.Datos;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages.Admin.ZonasPerfiles;

/// <summary>
/// Crear (sin id) o editar (con id) una zona y asignarle su perfil de cultivo
/// (RF-06, RF-07, RF-11, HU-05, HU-07, RN-01).
/// El modo Automático/Manual no se edita aquí: se controla desde el Panel y el Detalle de zona (RF-27).
/// </summary>
public class ZonaModel(InvernaderoDbContext db, ServicioZonasPerfiles servicio) : PageModel
{
    public class Entradas
    {
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(50, ErrorMessage = "El nombre admite hasta 50 caracteres.")]
        [Display(Name = "Nombre")]
        public string Nombre { get; set; } = "";

        [StringLength(200, ErrorMessage = "La descripción admite hasta 200 caracteres.")]
        [Display(Name = "Descripción (opcional)")]
        public string? Descripcion { get; set; }

        [Required(ErrorMessage = "El identificador del dispositivo es obligatorio.")]
        [StringLength(50, ErrorMessage = "El identificador admite hasta 50 caracteres.")]
        [RegularExpression("^[A-Za-z0-9_-]+$", ErrorMessage = "Use solo letras, números, guion o guion bajo (sin espacios).")]
        [Display(Name = "Identificador del dispositivo")]
        public string DispositivoId { get; set; } = "";

        // Nullable para que [Required] funcione con la opción vacía "Seleccione…" (HU-07.2).
        [Required(ErrorMessage = "Seleccione un perfil de cultivo.")]
        [Display(Name = "Perfil de cultivo")]
        public int? PerfilCultivoId { get; set; }

        [Range(0.01, ServicioZonasPerfiles.CaudalMaximo, ErrorMessage = "El caudal debe ser mayor que 0 y hasta 100 L/min.")]
        [Display(Name = "Caudal del riego (L/min)")]
        public double CaudalLitrosPorMinuto { get; set; } = 2.0;
    }

    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public Entradas Entrada { get; set; } = new();

    public IReadOnlyList<SelectListItem> Perfiles { get; private set; } = [];

    public bool EsNuevo => Id is null;

    public async Task<IActionResult> OnGetAsync()
    {
        await CargarPerfilesAsync();

        if (EsNuevo)
        {
            return Page();
        }

        var zona = await db.Zonas.AsNoTracking().SingleOrDefaultAsync(z => z.Id == Id);
        if (zona is null)
        {
            return NotFound();
        }

        Entrada = new Entradas
        {
            Nombre = zona.Nombre,
            Descripcion = zona.Descripcion,
            DispositivoId = zona.DispositivoId,
            PerfilCultivoId = zona.PerfilCultivoId,
            CaudalLitrosPorMinuto = zona.CaudalLitrosPorMinuto
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            await CargarPerfilesAsync();
            return Page();
        }

        var datos = new DatosZona(Entrada.Nombre, Entrada.Descripcion, Entrada.DispositivoId,
            Entrada.PerfilCultivoId!.Value, Entrada.CaudalLitrosPorMinuto);
        var actorId = User.ObtenerUsuarioId();
        var resultado = EsNuevo
            ? await servicio.CrearZonaAsync(datos, actorId)
            : await servicio.EditarZonaAsync(Id!.Value, datos, actorId);

        if (!resultado.Exito)
        {
            ModelState.AddModelError(resultado.Campo is null ? "" : $"Entrada.{resultado.Campo}", resultado.Error!);
            await CargarPerfilesAsync();
            return Page();
        }

        TempData["Mensaje"] = EsNuevo ? "Zona creada." : "Zona actualizada. Los cambios aplican desde la siguiente lectura.";
        return RedirectToPage("Index");
    }

    private async Task CargarPerfilesAsync()
    {
        Perfiles = await db.PerfilesCultivo
            .AsNoTracking()
            .OrderBy(p => p.Nombre)
            .Select(p => new SelectListItem(p.Nombre, p.Id.ToString()))
            .ToListAsync();
    }
}
