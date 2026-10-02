using System.Net;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>Pantalla /Reportes (RF-25, RF-43, RF-44, RF-45, HU-19, HU-20, HU-23, RNF-10).</summary>
public class ReportesWebTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    private async Task<int> PrepararLecturasZona2Async()
    {
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        var zona = await db.Zonas.SingleAsync(z => z.DispositivoId == "sim-zona2");
        if (!await db.Lecturas.AnyAsync(l => l.ZonaId == zona.Id))
        {
            for (var i = 1; i <= 3; i++)
            {
                db.Lecturas.Add(new Lectura
                {
                    ZonaId = zona.Id, DispositivoId = "sim-zona2", FechaUtc = DateTime.UtcNow.AddMinutes(-10 * i),
                    Temperatura = 20 + i, HumedadAire = 70, HumedadSuelo = 60, Luz = 800
                });
            }
            db.PeriodosRiego.Add(new PeriodoRiego
            {
                ZonaId = zona.Id, InicioUtc = DateTime.UtcNow.AddMinutes(-40), FinUtc = DateTime.UtcNow.AddMinutes(-30),
                Origen = OrigenAccion.Automatica
            });
            await db.SaveChangesAsync();
        }
        return zona.Id;
    }

    private Task<HttpClient> OperadorAsync() =>
        AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

    [Fact]
    public async Task Reportes_ExigeSesion_RNF10()
    {
        var respuesta = await AyudaSesion.CrearCliente(fabrica).GetAsync("/Reportes");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
    }

    [Fact]
    public async Task Historial_ConDatos_MuestraLaGrafica_HU19()
    {
        var zona = await PrepararLecturasZona2Async();

        var html = await (await OperadorAsync()).GetStringAsync($"/Reportes?ZonaId={zona}&Variable=Temperatura");

        Assert.Contains("Zona 2 · Lechuga · Temperatura (°C)", html);
        Assert.Contains("id=\"grafica-historial\"", html);
        Assert.Contains("id=\"datos-historial\"", html);
        Assert.Contains("\"minimo\":15", html); // límites del perfil Lechuga para las líneas punteadas
        Assert.Contains("/js/graficas.js", html);
    }

    [Fact]
    public async Task Historial_SinDatos_MuestraMensajeClaro_HU19()
    {
        var zona = await PrepararLecturasZona2Async();

        var html = await (await OperadorAsync()).GetStringAsync($"/Reportes?ZonaId={zona}&Desde=2025-01-01&Hasta=2025-01-02");

        Assert.Contains("No hay lecturas de esta zona en el rango seleccionado.", html);
        Assert.DoesNotContain("id=\"grafica-historial\"", html);
    }

    [Fact]
    public async Task Historial_RangoMayorA31Dias_MuestraError()
    {
        var html = await (await OperadorAsync()).GetStringAsync("/Reportes?Desde=2026-01-01&Hasta=2026-03-01");

        Assert.Contains("El rango máximo es de 31 días.", html);
    }

    [Fact]
    public async Task Resumen_MuestraEstadisticasRiegoYAgua_HU20_HU23()
    {
        await PrepararLecturasZona2Async();

        var html = await (await OperadorAsync()).GetStringAsync("/Reportes?Pestana=Resumen");

        Assert.Contains("Agua (L)", html);
        Assert.Contains("promedio / mínimo / máximo", html);
        Assert.Contains("Zona 2 · Lechuga", html);
        Assert.Contains("22 / 21 / 23", html);   // temperatura de las 3 lecturas
        Assert.Contains("<strong>20</strong>", html); // 10 min de riego × 2 L/min
    }

    [Fact]
    public async Task Menu_TieneEnlaceAReportes()
    {
        var html = await (await OperadorAsync()).GetStringAsync("/");

        Assert.Contains("href=\"/Reportes\"", html);
    }
}
