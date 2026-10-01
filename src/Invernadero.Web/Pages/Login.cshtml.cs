using System.ComponentModel.DataAnnotations;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages;

/// <summary>
/// Inicio de sesión con correo y contraseña (RF-01, HU-01). Única página accesible sin sesión.
/// </summary>
[AllowAnonymous]
public class LoginModel(ServicioUsuarios usuarios, ServicioEventos eventos) : PageModel
{
    // Mismo mensaje para cualquier fallo, sin revelar qué dato está mal (HU-01.2).
    public const string MensajeCredencialesInvalidas = "Correo o contraseña incorrectos.";

    public class Entradas
    {
        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "Escriba un correo válido.")]
        [Display(Name = "Correo")]
        public string Correo { get; set; } = "";

        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Contrasena { get; set; } = "";
    }

    [BindProperty]
    public Entradas Entrada { get; set; } = new();

    /// <summary>Página a la que se intentaba entrar antes de pedir el login.</summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Index");
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var usuario = await usuarios.ValidarCredencialesAsync(Entrada.Correo, Entrada.Contrasena);
        if (usuario is null)
        {
            Error = MensajeCredencialesInvalidas;
            return Page();
        }

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, ClaimsUsuario.Crear(usuario));
        await eventos.RegistrarAsync(TipoEvento.InicioSesion, $"{usuario.Nombre} inició sesión.", usuarioId: usuario.Id);

        // Solo se regresa a direcciones de este mismo sitio (evita redirecciones a sitios externos).
        return Url.IsLocalUrl(ReturnUrl) ? LocalRedirect(ReturnUrl) : RedirectToPage("/Index");
    }
}
