using System.Net;
using Analisis.Academico.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Panorama.Application;
using Panorama.Domain;
using Panorama.Infrastructure;
using Xunit;

namespace Panorama.Tests;

public class PanoramaMvcTests : IClassFixture<WebApplicationFactory<HomeController>>
{
    private readonly WebApplicationFactory<HomeController> _host;
    public PanoramaMvcTests(WebApplicationFactory<HomeController> host) => _host = host;

    [Fact]
    public async Task Index_FiltroDesconocido_RechazaSinReflejarEntrada()
    {
        using var cliente = _host.CreateClient();
        var respuesta = await cliente.GetAsync("/?programa=valor-desconocido");
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.DoesNotContain("valor-desconocido", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Index_FuenteIlegible_MuestraErrorSinDetallesInternos()
    {
        using var host = _host.WithWebHostBuilder(b => b.ConfigureServices(s =>
            s.AddSingleton<IFuentePanorama, FuenteIlegible>()));
        using var cliente = host.CreateClient();
        var respuesta = await cliente.GetAsync("/");
        var html = await respuesta.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Contains("Fuente no disponible", html);
        Assert.DoesNotContain("detalle-interno", html);
    }

    private class FuenteIlegible : IFuentePanorama
    {
        private readonly FuenteDemostracion _catalogo = new();
        public IReadOnlyList<Opcion> Programas => _catalogo.Programas;
        public IReadOnlyList<Opcion> Periodos => _catalogo.Periodos;
        public Cohorte? Leer(string programa, string periodo) => throw new InvalidDataException("detalle-interno");
    }
}
