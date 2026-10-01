using System.Net;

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
