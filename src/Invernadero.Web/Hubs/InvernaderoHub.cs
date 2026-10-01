using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Invernadero.Web.Hubs;

/// <summary>
/// Canal de tiempo real hacia el navegador (RF-21), en /hubs/invernadero.
/// Solo el servidor envía datos (a través de NotificadorTiempoReal); el navegador no puede
/// ejecutar acciones por aquí (decisión D8): las acciones van por POST con antiforgery.
/// Exige sesión iniciada (RNF-10).
/// </summary>
[Authorize]
public class InvernaderoHub : Hub
{
}
