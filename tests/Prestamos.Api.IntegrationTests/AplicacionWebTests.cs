using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Publicación en un solo contenedor: la API sirve la aplicación Angular desde `wwwroot`.</summary>
public sealed class AplicacionWebTests : IDisposable
{
    private readonly string _wwwroot = Directory.CreateTempSubdirectory("prestamos-web-").FullName;
    private readonly WebApplicationFactory<Program> _factory;

    public AplicacionWebTests()
    {
        File.WriteAllText(Path.Combine(_wwwroot, "index.html"), "<app-root></app-root>");
        File.WriteAllText(Path.Combine(_wwwroot, "main-ABCD1234.js"), "// app");
        _factory = new Fabrica(_wwwroot);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/prestamos/nuevo")]
    public async Task Las_rutas_de_la_aplicacion_devuelven_la_pagina_con_su_politica(string ruta)
    {
        var respuesta = await _factory.CreateClient().GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("app-root");
        respuesta.Headers.GetValues("Content-Security-Policy").Single().Should().Contain("script-src 'self'");
        respuesta.Headers.CacheControl!.NoCache.Should().BeTrue();
    }

    [Fact]
    public async Task Los_archivos_con_hash_se_cachean()
    {
        var respuesta = await _factory.CreateClient().GetAsync("/main-ABCD1234.js");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Headers.CacheControl!.MaxAge.Should().Be(TimeSpan.FromDays(365));
    }

    [Fact]
    public async Task Una_ruta_de_api_inexistente_sigue_siendo_404_y_la_api_conserva_su_politica()
    {
        var cliente = _factory.CreateClient();

        (await cliente.GetAsync("/api/v1/no-existe")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var salud = await cliente.GetAsync("/health");
        salud.Headers.GetValues("Content-Security-Policy").Single().Should().StartWith("default-src 'none'");
    }

    [Fact]
    public async Task Solo_con_el_ajuste_activo_se_pide_a_los_buscadores_no_mostrar_la_pagina()
    {
        using var oculta = _factory.WithWebHostBuilder(b => b.UseSetting("Buscadores:Ocultar", "true"));

        var deQa = await oculta.CreateClient().GetAsync("/");
        var deProduccion = await _factory.CreateClient().GetAsync("/");

        deQa.Headers.GetValues("X-Robots-Tag").Should().Equal("noindex, nofollow");
        deProduccion.Headers.Contains("X-Robots-Tag").Should().BeFalse();
    }

    public void Dispose()
    {
        _factory.Dispose();
        Directory.Delete(_wwwroot, recursive: true);
    }

    private sealed class Fabrica(string wwwroot) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseWebRoot(wwwroot);
            builder.UseSetting("ConnectionStrings:Prestamos", "Server=no-existe;Database=x");
            builder.UseSetting("Jwt:Key", "clave-solo-para-pruebas-automatizadas-0123456789");
        }
    }
}
