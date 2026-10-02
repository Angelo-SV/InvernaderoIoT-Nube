using System.Net;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>Panel en tiempo real desde el navegador (RF-20, RF-21, RF-24, HU-08).</summary>
public class PanelWebTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    [Fact]
    public async Task Panel_MuestraUnaTarjetaPorZonaConSuPerfil_RF20()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/");

        Assert.Equal(3, CantidadDe(html, "class=\"card h-100 tarjeta-zona\""));
        Assert.Contains("Zona 1 · Tomate", html);
        Assert.Contains("Perfil: Lechuga", html);
        Assert.Contains("Perfil: Fresa", html);
        // Sin lecturas todavía: conexión "Sin datos" con ícono + texto (RNF-05).
        Assert.Contains("Sin datos", html);
        Assert.Contains("Automático", html);
        Assert.Contains("Apagado", html);
        // Cada variable tiene su rango ideal visible.
        Assert.Contains("Ideal 18 – 30 °C", html);
    }

    [Fact]
    public async Task Panel_MuestraLosUltimosEventos_RF24()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/");

        Assert.Contains("Últimos eventos", html);
        Assert.Contains("inició sesión", html); // el propio inicio de sesión ya es un evento
    }

    [Fact]
    public async Task Panel_CargaElClienteDeTiempoReal_RF21()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/");

        Assert.Contains("/lib/signalr/signalr.min.js", html);
        Assert.Contains("/js/panel.js", html);
    }

    [Fact]
    public async Task HubDeTiempoReal_ExigeSesion_RNF10()
    {
        var anonimo = AyudaSesion.CrearCliente(fabrica);
        var conSesion = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var sinSesion = await anonimo.PostAsync("/hubs/invernadero/negotiate?negotiateVersion=1", null);
        var autorizado = await conSesion.PostAsync("/hubs/invernadero/negotiate?negotiateVersion=1", null);

        Assert.NotEqual(HttpStatusCode.OK, sinSesion.StatusCode);
        Assert.Equal(HttpStatusCode.OK, autorizado.StatusCode);
    }

    [Fact]
    public async Task Encabezado_MuestraElNumeroDeAlertasActivas_RF42()
    {
        int activas;
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            var zona = await db.Zonas.FirstAsync();
            db.Alertas.Add(new Alerta
            {
                ZonaId = zona.Id, Tipo = TipoAlerta.FueraDeRango, Variable = Variable.Temperatura,
                Severidad = Severidad.Advertencia, Estado = EstadoAlerta.Activa,
                Mensaje = "Prueba", FechaCreacionUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            activas = await db.Alertas.CountAsync(a => a.Estado == EstadoAlerta.Activa);
        }
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync("/Cuenta/CambiarContrasena"); // cualquier pantalla con sesión

        Assert.Matches($"id=\"contador-alertas\" class=\"badge ms-1 text-bg-danger\"\\s+aria-label=\"alertas activas\">{activas}</span>", html);
        Assert.Contains("/js/tiempo-real.js", html);
    }

    [Fact]
    public async Task Login_NoCargaElTiempoReal()
    {
        var html = await AyudaSesion.CrearCliente(fabrica).GetStringAsync("/Login");

        // (El "importmap" de la plantilla lista todos los .js del sitio; lo que importa es que no se cargue con <script src>.)
        Assert.DoesNotContain("<script src=\"/js/tiempo-real.js", html);
        Assert.DoesNotContain("contador-alertas", html);
    }

    private static int CantidadDe(string texto, string buscado)
    {
        var cantidad = 0;
        for (var i = texto.IndexOf(buscado, StringComparison.Ordinal); i >= 0; i = texto.IndexOf(buscado, i + 1, StringComparison.Ordinal))
        {
            cantidad++;
        }
        return cantidad;
    }
}
