using System.ComponentModel.DataAnnotations;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages.Cuenta;

/// <summary>Cada usuario cambia su propia contraseña (RF-05, HU-21).</summary>
public class CambiarContrasenaModel(ServicioUsuarios servicio) : PageModel
{
    public class Entradas
    {
        [Required(ErrorMessage = "Escriba su contraseña actual.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña actual")]
        public string Actual { get; set; } = "";

        [Required(ErrorMessage = "Escriba la nueva contraseña.")]
        [StringLength(100, MinimumLength = ServicioUsuarios.LongitudMinimaContrasena,
            ErrorMessage = "La nueva contraseña debe tener al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Nueva contraseña")]
        public string Nueva { get; set; } = "";

        [Required(ErrorMessage = "Confirme la nueva contraseña.")]
        [Compare(nameof(Nueva), ErrorMessage = "La confirmación no coincide con la nueva contraseña.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirmar nueva contraseña")]
        public string Confirmacion { get; set; } = "";
    }

    [BindProperty]
    public Entradas Entrada { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var resultado = await servicio.CambiarContrasenaAsync(User.ObtenerUsuarioId() ?? 0, Entrada.Actual, Entrada.Nueva);
        if (!resultado.Exito)
        {
            ModelState.AddModelError(resultado.Campo is null ? "" : $"Entrada.{resultado.Campo}", resultado.Error!);
            return Page();
        }

        TempData["Mensaje"] = "Su contraseña se cambió correctamente.";
        return RedirectToPage("/Index");
    }
}
