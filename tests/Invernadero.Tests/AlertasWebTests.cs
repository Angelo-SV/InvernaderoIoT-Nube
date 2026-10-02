using System.Net;
using Invernadero.Web.Datos;
using Invernadero.Web.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Invernadero.Tests;

/// <summary>Pantalla /Alertas: filtros y atención (RF-40, RF-41, HU-17.1, HU-18, RNF-10, RNF-12).</summary>
public class AlertasWebTests(FabricaWebPruebas fabrica) : IClassFixture<FabricaWebPruebas>
{
    /// <summary>Crea una alerta con un mensaje único para encontrarla en el HTML.</summary>
    private async Task<(int Id, string Mensaje)> CrearAlertaAsync(
        string dispositivo, EstadoAlerta estado = EstadoAlerta.Activa, Severidad severidad = Severidad.Critica)
    {
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        var zona = await db.Zonas.SingleAsync(z => z.DispositivoId == dispositivo);
        var mensaje = $"Alerta de prueba {Guid.NewGuid():N}";
        var alerta = new Alerta
        {
            ZonaId = zona.Id, Tipo = TipoAlerta.FueraDeRango, Variable = Variable.Temperatura,
            ValorObservado = 31.5, Umbral = 24, Severidad = severidad, Estado = estado,
            Mensaje = mensaje, FechaCreacionUtc = DateTime.UtcNow
        };
        db.Alertas.Add(alerta);
        await db.SaveChangesAsync();
        return (alerta.Id, mensaje);
    }

    private async Task<Alerta> BuscarAsync(int id)
    {
        using var scope = fabrica.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
        return await db.Alertas.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    private Task<HttpClient> OperadorAsync() =>
        AyudaSesion.ClienteConSesionAsync(fabrica, AyudaSesion.CorreoOperador, AyudaSesion.ContrasenaOperador);

    [Fact]
    public async Task Alertas_ExigeSesion_RNF10()
    {
        var respuesta = await AyudaSesion.CrearCliente(fabrica).GetAsync("/Alertas");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.StartsWith("/Login", respuesta.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Lista_MuestraZonaVariableValorUmbralYSeveridad_HU17()
    {
        var (_, mensaje) = await CrearAlertaAsync("sim-zona2");

        var html = await (await OperadorAsync()).GetStringAsync("/Alertas");

        Assert.Contains(mensaje, html);
        Assert.Contains("Zona 2 · Lechuga", html);
        Assert.Contains("31.5 °C", html);
        Assert.Contains("24 °C", html);
        Assert.Contains("Crítica", html);
        Assert.Contains("Atender", html);
    }

    [Fact]
    public async Task FiltroPorEstado_PorDefectoSoloActivas_HU18()
    {
        var (_, activa) = await CrearAlertaAsync("sim-zona2");
        var (_, atendida) = await CrearAlertaAsync("sim-zona2", EstadoAlerta.Atendida);
        var cliente = await OperadorAsync();

        var porDefecto = await cliente.GetStringAsync("/Alertas");
        var soloAtendidas = await cliente.GetStringAsync("/Alertas?Estado=Atendida");
        var todas = await cliente.GetStringAsync("/Alertas?Estado=Todas");

        Assert.Contains(activa, porDefecto);
        Assert.DoesNotContain(atendida, porDefecto);
        Assert.Contains(atendida, soloAtendidas);
        Assert.DoesNotContain(activa, soloAtendidas);
        Assert.Contains(activa, todas);
        Assert.Contains(atendida, todas);
    }

    [Fact]
    public async Task FiltroPorZona_HU18()
    {
        var (_, deZona2) = await CrearAlertaAsync("sim-zona2");
        var (_, deZona3) = await CrearAlertaAsync("sim-zona3");
        int idZona3;
        using (var scope = fabrica.Services.CreateScope())
        {
            idZona3 = (await scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>().Zonas
                .SingleAsync(z => z.DispositivoId == "sim-zona3")).Id;
        }

        var html = await (await OperadorAsync()).GetStringAsync($"/Alertas?ZonaId={idZona3}");

        Assert.Contains(deZona3, html);
        Assert.DoesNotContain(deZona2, html);
    }

    [Fact]
    public async Task FiltroPorFecha_SinResultados_MuestraMensajeClaro_HU18()
    {
        await CrearAlertaAsync("sim-zona2");
        var manana = DateTime.UtcNow.AddDays(2).ToString("yyyy-MM-dd");

        var html = await (await OperadorAsync()).GetStringAsync($"/Alertas?Estado=Todas&Desde={manana}");

        Assert.Contains("No hay alertas con estos filtros.", html);
    }

    [Fact]
    public async Task FiltroPorFecha_DeHoy_IncluyeLaAlerta()
    {
        var (_, mensaje) = await CrearAlertaAsync("sim-zona2");
        var ayer = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        var manana = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");

        var html = await (await OperadorAsync()).GetStringAsync($"/Alertas?Desde={ayer}&Hasta={manana}");

        Assert.Contains(mensaje, html);
    }

    [Fact]
    public async Task Atender_ConComentario_QuedaAtendidaPorElOperador_HU18()
    {
        var (id, _) = await CrearAlertaAsync("sim-zona2");
        var cliente = await OperadorAsync();

        var respuesta = await AyudaSesion.EnviarFormularioAsync(cliente, "/Alertas", new()
        {
            ["alertaId"] = id.ToString(),
            ["comentario"] = "Se abrió la ventilación del techo",
            ["Estado"] = "Activa"
        }, "/Alertas?handler=Atender");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        var alerta = await BuscarAsync(id);
        Assert.Equal(EstadoAlerta.Atendida, alerta.Estado);
        Assert.Equal("Se abrió la ventilación del techo", alerta.Comentario);
        Assert.NotNull(alerta.FechaAtencionUtc);
        using (var scope = fabrica.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InvernaderoDbContext>();
            var operador = await db.Usuarios.SingleAsync(u => u.Correo == AyudaSesion.CorreoOperador);
            Assert.Equal(operador.Id, alerta.AtendidaPorUsuarioId);
        }

        // En la lista de atendidas se ve quién la atendió y el comentario.
        var html = await cliente.GetStringAsync("/Alertas?Estado=Atendida");
        Assert.Contains("por Operador", html);
        Assert.Contains("«Se abrió la ventilación del techo»", html);
    }

    [Fact]
    public async Task Atender_SinToken_EsRechazado_RNF12()
    {
        var (id, _) = await CrearAlertaAsync("sim-zona2");
        var cliente = await OperadorAsync();

        var respuesta = await cliente.PostAsync("/Alertas?handler=Atender",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["alertaId"] = id.ToString() }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(EstadoAlerta.Activa, (await BuscarAsync(id)).Estado);
    }

    [Fact]
    public async Task Atender_ConComentarioMuyLargo_NoSeAtiende()
    {
        var (id, _) = await CrearAlertaAsync("sim-zona2");
        var cliente = await OperadorAsync();

        await AyudaSesion.EnviarFormularioAsync(cliente, "/Alertas", new()
        {
            ["alertaId"] = id.ToString(),
            ["comentario"] = new string('x', 501)
        }, "/Alertas?handler=Atender");

        Assert.Equal(EstadoAlerta.Activa, (await BuscarAsync(id)).Estado);
    }
}
