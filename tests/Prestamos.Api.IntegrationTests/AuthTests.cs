using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class AuthTests(ApiFixture fixture)
{
    private const string Password = "Prueba-Segura-123";

    private static string Email() => $"u{Guid.NewGuid():N}@example.test";

    private HttpClient Cliente() => fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    private static Task<HttpResponseMessage> Registrar(HttpClient cliente, string email) =>
        cliente.PostAsJsonAsync("/api/v1/auth/registro",
            new { nombreNegocio = "Créditos Demo", nombre = "Persona Demo", email, password = Password, aceptaTerminos = true });

    private static string Cookie(HttpResponseMessage r) => r.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static HttpRequestMessage ConCookie(string ruta, string cookie)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, ruta);
        peticion.Headers.Add("Cookie", cookie);
        return peticion;
    }

    [Fact]
    public async Task Registro_login_y_usuario_actual()
    {
        var cliente = Cliente();
        var email = Email();

        var registro = await Registrar(cliente, email);
        registro.StatusCode.Should().Be(HttpStatusCode.Created);
        var setCookie = registro.Headers.GetValues("Set-Cookie").Single();
        setCookie.Should().ContainEquivalentOf("httponly").And.ContainEquivalentOf("samesite=strict")
            .And.ContainEquivalentOf("secure").And.Contain("path=/api/v1/auth");

        var login = await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, aceptaTerminos = true });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = (await Json(login)).GetProperty("accessToken").GetString();

        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var yo = await Json(await cliente.GetAsync("/api/v1/auth/yo"));
        yo.GetProperty("email").GetString().Should().Be(email);
        yo.GetProperty("rol").GetString().Should().Be("Administrador");
        yo.GetProperty("tenantNombre").GetString().Should().Be("Créditos Demo");
    }

    [Fact]
    public async Task El_refresh_rota_y_el_logout_revoca()
    {
        var cliente = Cliente();
        var original = Cookie(await Registrar(cliente, Email()));

        var primero = await cliente.SendAsync(ConCookie("/api/v1/auth/refresh", original));
        primero.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotada = Cookie(primero);
        rotada.Should().NotBe(original);

        var reuso = await cliente.SendAsync(ConCookie("/api/v1/auth/refresh", original));
        reuso.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Json(reuso)).GetProperty("code").GetString().Should().Be("sesion_invalida");

        (await cliente.SendAsync(ConCookie("/api/v1/auth/logout", rotada))).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        (await cliente.SendAsync(ConCookie("/api/v1/auth/refresh", rotada))).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task La_cuenta_se_bloquea_tras_cinco_fallos()
    {
        var cliente = Cliente();
        var email = Email();
        await Registrar(cliente, email);

        for (var i = 0; i < 5; i++)
        {
            (await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Incorrecta-123" }))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var conLaBuena = await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, aceptaTerminos = true });
        conLaBuena.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Json(conLaBuena)).GetProperty("code").GetString().Should().Be("credenciales_invalidas");
    }

    [Fact]
    public async Task Correo_repetido_y_datos_invalidos_devuelven_ProblemDetails()
    {
        var cliente = Cliente();
        var email = Email();
        await Registrar(cliente, email);

        var repetido = await Registrar(cliente, email);
        repetido.StatusCode.Should().Be(HttpStatusCode.Conflict);
        repetido.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await Json(repetido)).GetProperty("code").GetString().Should().Be("email_en_uso");

        var invalido = await cliente.PostAsJsonAsync("/api/v1/auth/login", new { email = "", password = "" });
        invalido.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var cuerpo = await Json(invalido);
        cuerpo.GetProperty("code").GetString().Should().Be("validacion");
        cuerpo.GetProperty("errors").TryGetProperty("email", out _).Should().BeTrue();
        cuerpo.GetProperty("correlationId").GetString().Should().NotBeNullOrEmpty();

        var malformado = await cliente.PostAsync("/api/v1/auth/login",
            new StringContent("{no", System.Text.Encoding.UTF8, "application/json"));
        malformado.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Json(malformado)).GetProperty("code").GetString().Should().Be("validacion");
    }

    [Fact]
    public async Task Sin_token_responde_401_con_encabezados_de_seguridad()
    {
        var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/yo");
        peticion.Headers.Add("X-Correlation-Id", "prueba-123");

        var respuesta = await Cliente().SendAsync(peticion);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Json(respuesta)).GetProperty("code").GetString().Should().Be("no_autenticado");
        respuesta.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        respuesta.Headers.GetValues("X-Frame-Options").Should().Equal("DENY");
        respuesta.Headers.GetValues("X-Correlation-Id").Should().Equal("prueba-123");
    }

    [Fact]
    public async Task Los_health_checks_responden_sin_autenticacion()
    {
        var cliente = Cliente();

        (await cliente.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task El_login_tiene_limite_de_peticiones()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosLimite"), limiteAuth: 2);
        var cliente = factory.CreateClient();
        var datos = new { email = Email(), password = Password };

        await cliente.PostAsJsonAsync("/api/v1/auth/login", datos);
        await cliente.PostAsJsonAsync("/api/v1/auth/login", datos);
        var tercera = await cliente.PostAsJsonAsync("/api/v1/auth/login", datos);

        tercera.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await Json(tercera)).GetProperty("code").GetString().Should().Be("demasiadas_peticiones");
    }
}
