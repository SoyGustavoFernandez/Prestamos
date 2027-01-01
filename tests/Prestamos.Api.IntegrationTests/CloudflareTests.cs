using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Prestamos.Api.IntegrationTests;

/// <summary>El límite de intentos se aplica a la IP del usuario, no a la del servidor de Cloudflare.</summary>
[Collection("api")]
public class CloudflareTests(ApiFixture fixture)
{
    /// <summary>Simula la IP con la que llega la conexión después del proxy.</summary>
    private sealed class Origen : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, siguiente) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers["X-Prueba-Origen"].ToString());
                return siguiente(context);
            });
            next(app);
        };
    }

    private HttpClient Cliente() => new ApiFactory(fixture.CadenaConexion("PrestamosApi"), limiteAuth: 3)
        .WithWebHostBuilder(b => b
            .UseSetting("ForwardedHeaders:Enabled", "true")
            .ConfigureTestServices(s => s.AddTransient<IStartupFilter, Origen>()))
        .CreateClient();

    private static async Task<HttpStatusCode> Intento(HttpClient c, string origen, string? usuario)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email = "nadie@example.test", password = "Incorrecta-123" }),
        };
        peticion.Headers.Add("X-Prueba-Origen", origen);
        if (usuario is not null)
        {
            peticion.Headers.Add("CF-Connecting-IP", usuario);
        }

        return (await c.SendAsync(peticion)).StatusCode;
    }

    [Fact]
    public async Task Desde_Cloudflare_el_limite_sigue_al_usuario_aunque_cambie_el_servidor()
    {
        var cliente = Cliente();
        foreach (var servidor in new[] { "172.68.1.1", "162.158.2.2", "104.16.3.3" })
        {
            (await Intento(cliente, servidor, "203.0.113.7")).Should().Be(HttpStatusCode.Unauthorized);
        }

        (await Intento(cliente, "172.70.4.4", "203.0.113.7")).Should().Be(HttpStatusCode.TooManyRequests);
        (await Intento(cliente, "172.70.4.4", "203.0.113.8")).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Fuera_de_Cloudflare_la_cabecera_se_ignora()
    {
        var cliente = Cliente();
        foreach (var falsa in new[] { "203.0.113.1", "203.0.113.2", "203.0.113.3" })
        {
            (await Intento(cliente, "198.51.100.9", falsa)).Should().Be(HttpStatusCode.Unauthorized);
        }

        (await Intento(cliente, "198.51.100.9", "203.0.113.4")).Should().Be(HttpStatusCode.TooManyRequests);
    }
}
