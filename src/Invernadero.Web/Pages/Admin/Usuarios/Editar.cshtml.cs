using System.ComponentModel.DataAnnotations;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Invernadero.Web.Pages.Admin.Usuarios;

/// <summary>
/// Crear (sin id) o editar (con id) un usuario (RF-03, HU-03).
/// Al editar, el campo de contraseña es opcional y sirve para restablecerla.
/// </summary>
public class EditarModel(InvernaderoDbContext db, ServicioUsuarios servicio) : PageModel
{
    public class Entradas
    {
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(100, ErrorMessage = "El nombre admite hasta 100 caracteres.")]
        [Display(Name = "Nombre")]
        public string Nombre { get; set; } = "";

        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "Escriba un correo válido.")]
        [StringLength(150, ErrorMessage = "El correo admite hasta 150 caracteres.")]
        [Display(Name = "Correo")]
        public string Correo { get; set; } = "";

        [Required(ErrorMessage = "El rol es obligatorio.")]
        [Display(Name = "Rol")]
        public Rol? Rol { get; set; }

        [StringLength(100, MinimumLength = ServicioUsuarios.LongitudMinimaContrasena,
            ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string? Contrasena { get; set; }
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

        var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == Id);
        if (usuario is null)
        {
            return NotFound();
        }

        Entrada = new Entradas { Nombre = usuario.Nombre, Correo = usuario.Correo, Rol = usuario.Rol };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (EsNuevo && string.IsNullOrWhiteSpace(Entrada.Contrasena))
        {
            ModelState.AddModelError("Entrada.Contrasena", "La contraseña inicial es obligatoria.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var datos = new DatosUsuario(Entrada.Nombre, Entrada.Correo, Entrada.Rol!.Value, Entrada.Contrasena);
        var actorId = User.ObtenerUsuarioId();
        var resultado = EsNuevo
            ? await servicio.CrearAsync(datos, actorId)
            : await servicio.EditarAsync(Id!.Value, datos, actorId);

        if (!resultado.Exito)
        {
            ModelState.AddModelError(resultado.Campo is null ? "" : $"Entrada.{resultado.Campo}", resultado.Error!);
            return Page();
        }

        TempData["Mensaje"] = EsNuevo ? "Usuario creado." : "Usuario actualizado.";
        return RedirectToPage("Index");
    }
}
