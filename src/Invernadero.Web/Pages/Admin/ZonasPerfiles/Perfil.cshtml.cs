using System.ComponentModel.DataAnnotations;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages.Admin.ZonasPerfiles;

/// <summary>
/// Crear (sin id) o editar (con id) un perfil de cultivo (RF-09, RF-10, RF-12, HU-06).
/// La validación de rangos (RN-03) está en ValidadorPerfil.
/// </summary>
public class PerfilModel(InvernaderoDbContext db, ServicioZonasPerfiles servicio) : PageModel
{
    public class Entradas
    {
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(ValidadorPerfil.LongitudMaximaNombre, ErrorMessage = "El nombre admite hasta 50 caracteres.")]
        [Display(Name = "Nombre del cultivo")]
        public string Nombre { get; set; } = "";

        [Display(Name = "Temperatura mínima (°C)")] public double TempMin { get; set; }
        [Display(Name = "Temperatura máxima (°C)")] public double TempMax { get; set; }
        [Display(Name = "Humedad del aire mínima (%)")] public double HumAireMin { get; set; }
        [Display(Name = "Humedad del aire máxima (%)")] public double HumAireMax { get; set; }
        [Display(Name = "Humedad del suelo mínima (%)")] public double HumSueloMin { get; set; }
        [Display(Name = "Humedad del suelo máxima (%)")] public double HumSueloMax { get; set; }
        [Display(Name = "Luz mínima (lx)")] public double LuzMin { get; set; }
        [Display(Name = "Luz máxima (lx)")] public double LuzMax { get; set; } = 20_000;

        [Display(Name = "Duración del riego (min)")] public int DuracionRiegoMin { get; set; } = 2;
        [Display(Name = "Espera entre riegos (min)")] public int EsperaRiegoMin { get; set; } = 15;

        public PerfilCultivo APerfil() => new()
        {
            Nombre = Nombre ?? "",
            TempMin = TempMin, TempMax = TempMax,
            HumAireMin = HumAireMin, HumAireMax = HumAireMax,
            HumSueloMin = HumSueloMin, HumSueloMax = HumSueloMax,
            LuzMin = LuzMin, LuzMax = LuzMax,
            DuracionRiegoMin = DuracionRiegoMin, EsperaRiegoMin = EsperaRiegoMin
        };

        public static Entradas Desde(PerfilCultivo p) => new()
        {
            Nombre = p.Nombre,
            TempMin = p.TempMin, TempMax = p.TempMax,
            HumAireMin = p.HumAireMin, HumAireMax = p.HumAireMax,
            HumSueloMin = p.HumSueloMin, HumSueloMax = p.HumSueloMax,
            LuzMin = p.LuzMin, LuzMax = p.LuzMax,
            DuracionRiegoMin = p.DuracionRiegoMin, EsperaRiegoMin = p.EsperaRiegoMin
        };
    }

    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public Entradas Entrada { get; set; } = new();

    public bool EsNuevo => Id is null;

    public async Task<IActionResult> OnGetAsync()
    {
        if (EsNuevo)
        {
            return Page();
        }

        var perfil = await db.PerfilesCultivo.AsNoTracking().SingleOrDefaultAsync(p => p.Id == Id);
        if (perfil is null)
        {
            return NotFound();
        }

        Entrada = Entradas.Desde(perfil);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var perfil = Entrada.APerfil();

        // Se muestran todos los errores de rango a la vez, cada uno junto a su campo (HU-06.1).
        foreach (var error in ValidadorPerfil.Validar(perfil))
        {
            ModelState.AddModelError($"Entrada.{error.Campo}", error.Mensaje);
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var actorId = User.ObtenerUsuarioId();
        var resultado = EsNuevo
            ? await servicio.CrearPerfilAsync(perfil, actorId)
            : await servicio.EditarPerfilAsync(Id!.Value, perfil, actorId);

        if (!resultado.Exito)
        {
            ModelState.AddModelError(resultado.Campo is null ? "" : $"Entrada.{resultado.Campo}", resultado.Error!);
            return Page();
        }

        TempData["Mensaje"] = EsNuevo ? "Perfil creado." : "Perfil actualizado. Los cambios aplican desde la siguiente lectura.";
        return RedirectToPage("Index");
    }
}
