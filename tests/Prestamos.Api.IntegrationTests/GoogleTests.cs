using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Auth;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Acceso con Google. La validación real del token la hace Google; aquí se sustituye el verificador.</summary>
[Collection("api")]
public class GoogleTests(ApiFixture fixture)
{
    private const string Password = "Prueba-Segura-123";

    private static string Email() => $"g{Guid.NewGuid():N}@example.test";

    /// <summary>Credencial falsa: `sub|correo|nombre|autoritativo`.</summary>
    private static string Credencial(string email, bool autoritativo = true) =>
        $"{Guid.NewGuid():N}|{email}|Persona Google|{autoritativo}";

    private sealed class VerificadorFalso : IVerificadorGoogle
    {
        public Task<IdentidadGoogle?> VerificarAsync(string credential, CancellationToken ct)
        {
            var partes = credential.Split('|');
            return Task.FromResult(partes.Length == 4
                ? new IdentidadGoogle(partes[0], partes[1], partes[2], bool.Parse(partes[3]))
                : null);
        }
    }

    private sealed class Buzon : IEnviadorCorreo
    {
        public ConcurrentQueue<CorreoSaliente> Correos { get; } = new();

        public bool Configurado => true;

        public Task EnviarAsync(CorreoSaliente correo, CancellationToken ct)
        {
            Correos.Enqueue(correo);
            return Task.CompletedTask;
        }
    }

    private HttpClient Cliente() => fixture.Factory
        .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IVerificadorGoogle, VerificadorFalso>()))
        .CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
        });

    private static Task<HttpResponseMessage> Google(HttpClient c, string credential, string? nombreNegocio = null) =>
        c.PostAsJsonAsync("/api/v1/auth/google", new { credential, nombreNegocio, aceptaTerminos = true });

    private static Task<HttpResponseMessage> Registrar(HttpClient c, string email) =>
        c.PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = "Créditos Demo", nombre = "Persona Demo", email, password = Password, aceptaTerminos = true });

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static string Tenant(JsonElement sesion) => sesion.GetProperty("usuario").GetProperty("tenantId").GetString()!;

    [Fact]
    public async Task El_primer_ingreso_pide_el_negocio_y_los_siguientes_entran_directo()
    {
        var cliente = Cliente();
        var credencial = Credencial(Email());

        var sinNombre = await Google(cliente, credencial);
        sinNombre.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(sinNombre)).GetProperty("code").GetString().Should().Be("registro_requerido");

        var alta = await Google(cliente, credencial, "Créditos Google");
        alta.StatusCode.Should().Be(HttpStatusCode.OK);
        alta.Headers.GetValues("Set-Cookie").Single().Should().ContainEquivalentOf("httponly");
        var creada = await Json(alta);
        creada.GetProperty("usuario").GetProperty("nombre").GetString().Should().Be("Persona Google");
        creada.GetProperty("usuario").GetProperty("tenantNombre").GetString().Should().Be("Créditos Google");

        var otraVez = await Google(cliente, credencial);
        otraVez.StatusCode.Should().Be(HttpStatusCode.OK);
        Tenant(await Json(otraVez)).Should().Be(Tenant(creada));
    }

    [Fact]
    public async Task El_alta_con_Google_recibe_una_sola_bienvenida()
    {
        var buzon = new Buzon();
        var cliente = fixture.Factory
            .WithWebHostBuilder(b => b
                .UseSetting("App:UrlPublica", "https://prestamos.example.test")
                .ConfigureTestServices(s =>
                {
                    s.AddSingleton<IVerificadorGoogle, VerificadorFalso>();
                    s.AddSingleton<IEnviadorCorreo>(buzon);
                }))
            .CreateClient();
        var email = Email();
        var credencial = Credencial(email);

        (await Google(cliente, credencial, "Créditos Google")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Google(cliente, credencial)).StatusCode.Should().Be(HttpStatusCode.OK);

        for (var i = 0; i < 100 && buzon.Correos.IsEmpty; i++)
        {
            await Task.Delay(50);
        }

        await Task.Delay(300);
        var correo = buzon.Correos.Should().ContainSingle().Subject;
        correo.Para.Should().Be(email);
        correo.Texto.Should().Contain("Hola Persona Google:").And.Contain("Créditos Google");
    }

    [Fact]
    public async Task Un_token_de_Google_invalido_es_401()
    {
        var respuesta = await Google(Cliente(), "no-vale", "Negocio");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Json(respuesta)).GetProperty("code").GetString().Should().Be("google_invalido");
    }

    [Fact]
    public async Task Vincular_una_cuenta_con_contrasena_retira_los_accesos_anteriores()
    {
        var cliente = Cliente();
        var email = Email();
        var registro = await Registrar(cliente, email);
        var cookie = registro.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        var sesion = await Json(registro);

        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesion.GetProperty("accessToken").GetString());
        var creado = await cliente.PostAsJsonAsync("/api/v1/tokens-api", new { nombre = "Anterior" });
        var tokenApi = (await Json(creado)).GetProperty("token").GetString();
        cliente.DefaultRequestHeaders.Authorization = null;

        var vinculada = await Google(cliente, Credencial(email));
        vinculada.StatusCode.Should().Be(HttpStatusCode.OK);
        Tenant(await Json(vinculada)).Should().Be(Tenant(sesion));

        (await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var refresco = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refresco.Headers.Add("Cookie", cookie);
        (await cliente.SendAsync(refresco)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var resumen = new HttpRequestMessage(HttpMethod.Get, "/api/v1/resumen-diario");
        resumen.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokenApi);
        (await cliente.SendAsync(resumen)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task No_se_vincula_si_Google_no_administra_el_correo()
    {
        var cliente = Cliente();
        var email = Email();
        await Registrar(cliente, email);

        var respuesta = await Google(cliente, Credencial(email, autoritativo: false));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(respuesta)).GetProperty("code").GetString().Should().Be("vinculacion_no_disponible");
        (await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task La_pantalla_de_acceso_recibe_el_ID_de_cliente()
    {
        var cliente = fixture.Factory
            .WithWebHostBuilder(b => b.UseSetting("Auth:Google:ClientId", "id-de-prueba"))
            .CreateClient();

        var acceso = await Json(await cliente.GetAsync("/api/v1/auth/acceso"));

        acceso.GetProperty("googleClientId").GetString().Should().Be("id-de-prueba");
        acceso.GetProperty("conContrasena").GetBoolean().Should().BeTrue();
    }
}
