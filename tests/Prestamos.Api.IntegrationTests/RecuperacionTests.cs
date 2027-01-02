using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Prestamos.Application.Auth;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Recuperación de contraseña. El envío SMTP se sustituye por un buzón en memoria.</summary>
[Collection("api")]
public class RecuperacionTests(ApiFixture fixture)
{
    private const string Anterior = "Prueba-Segura-123";
    private const string Nueva = "Otra-Segura-456";

    private sealed class Buzon : IEnviadorCorreo
    {
        public ConcurrentQueue<CorreoSaliente> Correos { get; } = new();

        public bool Configurado => true;

        public Task EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Enqueue(correo);
            return Task.CompletedTask;
        }

        /// <summary>El envío va en segundo plano: se espera a que llegue.</summary>
        public async Task<string> TokenAsync()
        {
            for (var i = 0; i < 100 && Correos.IsEmpty; i++)
            {
                await Task.Delay(50);
            }

            var texto = Correos.Should().ContainSingle().Which.Texto;
            var desde = texto.IndexOf("/restablecer#", StringComparison.Ordinal) + "/restablecer#".Length;
            return texto[desde..].Split(['\r', '\n'])[0];
        }
    }

    private static string Email() => $"r{Guid.NewGuid():N}@example.test";

    private (HttpClient Cliente, Buzon Buzon, FakeTimeProvider Reloj) Preparar()
    {
        var buzon = new Buzon();
        var reloj = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var cliente = fixture.Factory
            .WithWebHostBuilder(b => b
                .UseSetting("App:UrlPublica", "https://prestamos.example.test")
                .ConfigureTestServices(s =>
                {
                    s.AddSingleton<IEnviadorCorreo>(buzon);
                    s.AddSingleton<TimeProvider>(reloj);
                }))
            .CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false,
            });
        return (cliente, buzon, reloj);
    }

    private static Task<HttpResponseMessage> Registrar(HttpClient c, string email) =>
        c.PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = "Créditos Demo", nombre = "Persona Demo", email, password = Anterior, aceptaTerminos = true });

    private static Task<HttpResponseMessage> Recuperar(HttpClient c, string email) =>
        c.PostAsJsonAsync("/api/v1/auth/recuperar", new { email });

    private static Task<HttpResponseMessage> Restablecer(HttpClient c, string token, string password = Nueva) =>
        c.PostAsJsonAsync("/api/v1/auth/restablecer", new { token, password });

    private static async Task<HttpStatusCode> Ingresar(HttpClient c, string email, string password) =>
        (await c.PostAsJsonAsync("/api/v1/auth/login", new { email, password })).StatusCode;

    private static async Task<string?> Codigo(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    [Fact]
    public async Task El_enlace_cambia_la_contrasena_una_sola_vez_y_cierra_las_sesiones()
    {
        var (cliente, buzon, _) = Preparar();
        var email = Email();
        var cookie = (await Registrar(cliente, email)).Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        (await Recuperar(cliente, email)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var token = await buzon.TokenAsync();
        buzon.Correos.Single().Para.Should().Be(email);
        buzon.Correos.Single().Texto.Should().Contain("https://prestamos.example.test/restablecer#");

        buzon.Correos.Single().Html.Should().Contain($"href=\"https://prestamos.example.test/restablecer#{token}\"")
            .And.Contain("Hola Persona Demo:");

        (await Restablecer(cliente, token)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await Ingresar(cliente, email, Anterior)).Should().Be(HttpStatusCode.Unauthorized);
        (await Ingresar(cliente, email, Nueva)).Should().Be(HttpStatusCode.OK);
        var refresco = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refresco.Headers.Add("Cookie", cookie);
        (await cliente.SendAsync(refresco)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var otraVez = await Restablecer(cliente, token, "Tercera-Segura-789");
        otraVez.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Codigo(otraVez)).Should().Be("enlace_invalido");
    }

    [Fact]
    public async Task Un_correo_sin_cuenta_responde_igual_y_no_envia_nada()
    {
        var (cliente, buzon, _) = Preparar();

        (await Recuperar(cliente, Email())).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await Task.Delay(300);
        buzon.Correos.Should().BeEmpty();
    }

    [Fact]
    public async Task Pedirlo_dos_veces_seguidas_envia_un_solo_correo()
    {
        var (cliente, buzon, _) = Preparar();
        var email = Email();
        await Registrar(cliente, email);

        await Recuperar(cliente, email);
        await Recuperar(cliente, email);

        await buzon.TokenAsync();
        await Task.Delay(300);
        buzon.Correos.Should().ContainSingle();
    }

    [Fact]
    public async Task Un_enlace_vencido_o_alterado_no_sirve()
    {
        var (cliente, buzon, reloj) = Preparar();
        var email = Email();
        await Registrar(cliente, email);
        await Recuperar(cliente, email);
        var token = await buzon.TokenAsync();

        var alterado = token[..^2] + (token.EndsWith("AA", StringComparison.Ordinal) ? "BB" : "AA");
        (await Restablecer(cliente, alterado)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Restablecer(cliente, "no-vale")).StatusCode.Should().Be(HttpStatusCode.Conflict);

        reloj.Advance(TimeSpan.FromMinutes(31));
        (await Restablecer(cliente, token)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Ingresar(cliente, email, Anterior)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Con_correo_la_cuenta_nueva_no_entra_hasta_confirmarlo()
    {
        var (_, buzon, _) = Preparar();
        var cliente = fixture.Factory
            .WithWebHostBuilder(b => b
                .UseSetting("Auth:VerificarCorreo", "true")
                .UseSetting("App:UrlPublica", "https://prestamos.example.test")
                .ConfigureTestServices(s => s.AddSingleton<IEnviadorCorreo>(buzon)))
            .CreateClient();
        var email = Email();

        var registro = await Registrar(cliente, email);
        registro.StatusCode.Should().Be(HttpStatusCode.Accepted);
        registro.Headers.Contains("Set-Cookie").Should().BeFalse();
        var antes = await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Anterior, aceptaTerminos = true });
        antes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Codigo(antes)).Should().Be("correo_sin_verificar");

        for (var i = 0; i < 100 && buzon.Correos.IsEmpty; i++)
        {
            await Task.Delay(50);
        }

        var texto = buzon.Correos.Should().ContainSingle().Which.Texto;
        var token = texto[(texto.IndexOf("/verificar#", StringComparison.Ordinal) + 11)..].Split(['\r', '\n'])[0];
        (await Restablecer(cliente, token)).StatusCode.Should().Be(HttpStatusCode.Conflict, "es otro propósito");
        (await cliente.PostAsJsonAsync("/api/v1/auth/verificar", new { token })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await cliente.PostAsJsonAsync("/api/v1/auth/verificar", new { token })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        for (var i = 0; i < 100 && buzon.Correos.Count < 2; i++)
        {
            await Task.Delay(50);
        }

        await Task.Delay(300);
        buzon.Correos.Should().HaveCount(2, "abrir el enlace otra vez no repite la bienvenida");
        var bienvenida = buzon.Correos.Last();
        bienvenida.Para.Should().Be(email);
        bienvenida.Asunto.Should().Be("Le damos la bienvenida a Kompila Préstamos");
        bienvenida.Texto.Should().Contain("Créditos Demo").And.Contain("https://prestamos.example.test");
        (await Ingresar(cliente, email, Anterior)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Sin_correo_configurado_la_opcion_no_se_ofrece()
    {
        var acceso = await (await fixture.Factory.CreateClient().GetAsync("/api/v1/auth/acceso"))
            .Content.ReadFromJsonAsync<JsonElement>();

        acceso.GetProperty("recuperacion").GetBoolean().Should().BeFalse();
    }
}
