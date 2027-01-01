using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Límites de peticiones del registro y del resumen diario (arquitectura §5).</summary>
[Collection("api")]
public class LimitesTests(ApiFixture fixture)
{
    private static object Registro() => new
    {
        nombreNegocio = "Créditos Demo",
        nombre = "Persona Demo",
        email = $"u{Guid.NewGuid():N}@example.test",
        password = Sesion.Password,
        aceptaTerminos = true,
    };

    [Fact]
    public async Task El_registro_tiene_limite_de_peticiones_e_indica_cuando_reintentar()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosLimiteRegistro"), limiteAuth: 2);
        var cliente = factory.CreateClient();

        (await cliente.PostAsJsonAsync("/api/v1/auth/registro", Registro())).StatusCode.Should().Be(HttpStatusCode.Created);
        (await cliente.PostAsJsonAsync("/api/v1/auth/registro", Registro())).StatusCode.Should().Be(HttpStatusCode.Created);
        var tercera = await cliente.PostAsJsonAsync("/api/v1/auth/registro", Registro());

        tercera.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        tercera.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(60));
        (await tercera.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .Should().Be("demasiadas_peticiones");
    }

    [Fact]
    public async Task El_resumen_diario_tiene_limite_de_peticiones()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosLimiteResumen"), limiteResumen: 2);
        var sesion = await Sesion.NuevaAsync(factory);
        var token = (await sesion.Post("/api/v1/tokens-api", new { nombre = "Límite" }))
            .Ok(HttpStatusCode.Created)["token"].GetString();
        var externo = factory.CreateClient();
        externo.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        (await externo.GetAsync("/api/v1/resumen-diario")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await externo.GetAsync("/api/v1/resumen-diario")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await externo.GetAsync("/api/v1/resumen-diario")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Cada_negocio_tiene_su_propio_limite_de_peticiones()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosLimiteNegocio"), limiteNegocio: 2);
        var uno = await Sesion.NuevaAsync(factory);
        var otro = await Sesion.NuevaAsync(factory, "Otro negocio");

        (await uno.Http.GetAsync("/api/v1/plan")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await uno.Http.GetAsync("/api/v1/planes")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await uno.Http.GetAsync("/api/v1/plan")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        (await otro.Http.GetAsync("/api/v1/plan")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Generar_archivos_tiene_un_limite_menor_que_no_bloquea_lo_demas()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosLimiteArchivos"), limiteArchivos: 1);
        var sesion = await Sesion.NuevaAsync(factory);

        (await sesion.Http.PostAsync("/api/v1/reportes/excel", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await sesion.Http.PostAsync("/api/v1/reportes/excel", null)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await sesion.Http.GetAsync("/api/v1/plan")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Renovar_la_sesion_tiene_limite_por_IP()
    {
        await using var factory = new ApiFactory(fixture.CadenaConexion("PrestamosLimiteSesion"), limiteSesion: 1);
        var cliente = factory.CreateClient();

        (await cliente.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await cliente.PostAsync("/api/v1/auth/refresh", null)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }
}
