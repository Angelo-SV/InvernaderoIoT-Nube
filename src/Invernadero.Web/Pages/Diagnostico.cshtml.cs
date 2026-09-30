using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Invernadero.Web.Servicios;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using MQTTnet;

namespace Invernadero.Web.Pages;

/// <summary>
/// Página TEMPORAL de la Fase 1 para comprobar que llegan los datos.
/// Solo funciona en el entorno de desarrollo. Se elimina en la Fase 3.
/// </summary>
public class DiagnosticoModel(
    InvernaderoDbContext db,
    EstadoZonasCache cache,
    IMqttClient clienteMqtt,
    IWebHostEnvironment entorno,
    HoraCostaRica hora) : PageModel
{
    public bool MqttConectado { get; private set; }

    public IReadOnlyList<InstantaneaZona> Zonas { get; private set; } = [];

    public IReadOnlyList<Lectura> UltimasLecturas { get; private set; } = [];

    public HoraCostaRica Hora => hora;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!entorno.IsDevelopment())
        {
            return NotFound();
        }

        MqttConectado = clienteMqtt.IsConnected;
        Zonas = cache.ObtenerInstantaneas();
        UltimasLecturas = await db.Lecturas
            .AsNoTracking()
            .OrderByDescending(l => l.Id)
            .Take(20)
            .ToListAsync();

        return Page();
    }
}
