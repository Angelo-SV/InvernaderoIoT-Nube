using System.Net;
using System.Text.Json;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>Detalle de zona con gráficas de 24 h (RF-23, RF-25, HU-09).</summary>
public class DetalleZonaWebTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    private async Task<int> IdZonaAsync(string dispositivo)
    {
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        return (await db.Zonas.SingleAsync(z => z.DispositivoId == dispositivo)).Id;
    }

    [Fact]
    public async Task Detalle_DeZonaActiva_MuestraTarjetaPerfilYGraficas_HU09()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var id = await IdZonaAsync("esp32-zona1");

        var html = await cliente.GetStringAsync($"/Zonas/Detalle/{id}");

        Assert.Contains("Zona 1 · Tomate", html);
        Assert.Contains("Perfil: Tomate", html);
        Assert.Contains("18 – 30 °C", html);
        Assert.Contains("grafica-temperatura", html);
        // Regresión: en el Detalle la tarjeta no usa h-100 (desbordaba las tarjetas de abajo sobre el pie).
        Assert.DoesNotContain("card h-100 tarjeta-zona", html);
        Assert.Contains("grafica-luz", html);
        Assert.Contains("/lib/chartjs/chart.umd.min.js", html);
        Assert.Contains("/js/zona.js", html);
    }

    [Fact]
    public async Task Detalle_DeZonaInexistente_Responde404()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/Zonas/Detalle/999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task DatosDeGraficas_Traen24HorasConPromediosYLimitesDelPerfil_RF23()
    {
        var id = await IdZonaAsync("sim-zona2");
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            var ahora = DateTime.UtcNow;
            db.Lecturas.AddRange(
                new Lectura { ZonaId = id, DispositivoId = "sim-zona2", FechaUtc = ahora.AddMinutes(-30), Temperatura = 20, HumedadAire = 70, HumedadSuelo = 60, Luz = 800 },
                new Lectura { ZonaId = id, DispositivoId = "sim-zona2", FechaUtc = ahora.AddHours(-30), Temperatura = 99, HumedadAire = 70, HumedadSuelo = 60, Luz = 800 });
            await db.SaveChangesAsync();
        }
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var json = await cliente.GetStringAsync($"/Zonas/Detalle/{id}?handler=Datos");

        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;
        var etiquetas = raiz.GetProperty("etiquetas").GetArrayLength();
        Assert.InRange(etiquetas, 288, 289); // 24 h en cubetas de 5 min (289 si la hora no cae justo en un borde)

        var temperaturas = raiz.GetProperty("temperatura").EnumerateArray()
            .Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToList();
        Assert.Equal([20.0], temperaturas); // la lectura de hace 30 h no entra

        var limites = raiz.GetProperty("perfil").GetProperty("temperatura");
        Assert.Equal(15, limites.GetProperty("min").GetDouble()); // perfil Lechuga
        Assert.Equal(24, limites.GetProperty("max").GetDouble());
    }

    [Fact]
    public async Task DatosDeGraficas_DeZonaInexistente_Responde404()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var respuesta = await cliente.GetAsync("/Zonas/Detalle/999?handler=Datos");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task RiegoProgramado_SeAgregaDesdeElDetalle_HU22()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var id = await IdZonaAsync("sim-zona3");

        var respuesta = await AyudaSesion.EnviarFormularioAsync(cliente, $"/Zonas/Detalle/{id}",
            new() { ["hora"] = "06:30", ["duracion"] = "3" }, $"/Zonas/Detalle/{id}?handler=AgregarRiego");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var html = await cliente.GetStringAsync($"/Zonas/Detalle/{id}");
        Assert.Contains("Riego programado agregado.", html);
        Assert.Contains("<strong>06:30</strong> · 3 min", html);
    }

    [Fact]
    public async Task RiegoProgramado_SinToken_EsRechazado_RNF12()
    {
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);
        var id = await IdZonaAsync("sim-zona3");

        var respuesta = await cliente.PostAsync($"/Zonas/Detalle/{id}?handler=AgregarRiego",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["hora"] = "07:00", ["duracion"] = "2" }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Detalle_MuestraSoloLosEventosDeEsaZona()
    {
        var id1 = await IdZonaAsync("esp32-zona1");
        var id3 = await IdZonaAsync("sim-zona3");
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            db.EventosSistema.AddRange(
                new EventoSistema { FechaUtc = DateTime.UtcNow, ZonaId = id1, Tipo = TipoEvento.Conexion, Descripcion = "Evento de la zona uno" },
                new EventoSistema { FechaUtc = DateTime.UtcNow, ZonaId = id3, Tipo = TipoEvento.Conexion, Descripcion = "Evento de la zona tres" });
            await db.SaveChangesAsync();
        }
        var cliente = await AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

        var html = await cliente.GetStringAsync($"/Zonas/Detalle/{id1}");

        Assert.Contains("Evento de la zona uno", html);
        Assert.DoesNotContain("Evento de la zona tres", html);
    }
}
