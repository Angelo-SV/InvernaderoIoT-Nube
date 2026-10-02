using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Invernadero.Web.Pages;

/// <summary>
/// Página de error en español (RNF-02). La usan el manejador de excepciones (fuera de Desarrollo)
/// y las páginas de código de estado: por ejemplo, una dirección que no existe llega aquí con codigo=404.
/// </summary>
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public class ErrorModel : PageModel
{
    public string? RequestId { get; set; }

    /// <summary>Código HTTP que originó la página (404, 400…); nulo si fue una excepción.</summary>
    public int? Codigo { get; private set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    public void OnGet(int? codigo)
    {
        Codigo = codigo;
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
    }

    // Si el error ocurrió en un POST, la página se vuelve a ejecutar con el mismo método.
    public void OnPost(int? codigo) => OnGet(codigo);
}
