using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Regresiones de `docs/revision-seguridad.md`.</summary>
[Collection("api")]
public class SeguridadTests(ApiFixture fixture)
{
    [Fact]
    public async Task Los_intentos_en_paralelo_tambien_bloquean_la_cuenta()
    {
        var sesion = await Sesion.NuevaAsync(fixture.Factory);
        var anonimo = fixture.Factory.CreateClient();
        Task<HttpResponseMessage> Entrar(string password) =>
            anonimo.PostAsJsonAsync("/api/v1/auth/login", new { email = sesion.Email, password });

        var fallos = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Entrar("Incorrecta-123")));

        fallos.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Unauthorized);
        (await Entrar(Sesion.Password)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Jwt:Key", "DEV-ONLY-jwt-signing-key-not-for-production-0123456789")]
    [InlineData("Seed:Enabled", "true")]
    [InlineData("Auth:RefreshCookieSecure", "false")]
    [InlineData("ConnectionStrings:Prestamos", "Server=x;Password=Dev_Only_Passw0rd!")]
    [InlineData("Storage:ConnectionString", "UseDevelopmentStorage=true")]
    [InlineData("Auth:PasswordEnabled", "false")]
    public void En_produccion_no_arranca_con_valores_de_desarrollo(string clave, string valor)
    {
        using var factory = new FabricaProduccion(clave, valor);

        var arrancar = () => factory.CreateClient();

        arrancar.Should().Throw<InvalidOperationException>().WithMessage($"*{clave}*");
    }

    [Theory]
    [InlineData("7")]
    [InlineData("Otro")]
    public async Task Un_tipo_de_plantilla_desconocido_es_400(string tipo)
    {
        var sesion = await Sesion.NuevaAsync(fixture.Factory);

        (await sesion.Put($"/api/v1/plantillas-mensaje/{tipo}", new { contenido = "Hola" }))
            .Falla(HttpStatusCode.BadRequest, "validacion");
        (await sesion.Post($"/api/v1/plantillas-mensaje/{tipo}/restaurar")).Falla(HttpStatusCode.BadRequest, "validacion");
    }

    [Fact]
    public async Task Los_valores_fuera_de_rango_son_400_y_no_500()
    {
        var sesion = await Sesion.NuevaAsync(fixture.Factory);

        (await sesion.Get("/api/v1/prestamos?page=2147483647&pageSize=100")).Falla(HttpStatusCode.BadRequest, "validacion");
        (await sesion.Post("/api/v1/clientes/buscar", new { page = int.MaxValue })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await sesion.Put("/api/v1/configuracion", new
        {
            nombreNegocio = "Créditos Demo", tasasDisponibles = (decimal[]?)null, pasoRedondeo = 0.01m,
            zonaHoraria = "America/Lima", periodoProrrogaFechaLibreMeses = 1, diasAvisoPrevio = 1,
        })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await sesion.Post("/api/v1/prestamos/vista-previa", new
        {
            capital = 100m, tipoInteres = "Manual", totalManual = 70_000_000_000_000_000_000_000_000m,
            modalidad = "Diario", numeroCuotas = 2, fechaEntrega = Hoy.ToString("yyyy-MM-dd"),
        })).Falla(HttpStatusCode.BadRequest, "validacion");
    }

    [Fact]
    public async Task Un_formulario_mal_formado_es_400()
    {
        var sesion = await Sesion.NuevaAsync(fixture.Factory);
        var cuerpo = new StringContent("--x\r\nsin terminar");
        cuerpo.Headers.ContentType = MediaTypeHeaderValue.Parse("multipart/form-data; boundary=x");

        var respuesta = await sesion.Http.PostAsync($"/api/v1/prestamos/{Guid.NewGuid()}/contrato/firmado", cuerpo);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task La_plantilla_de_contrato_limita_las_repeticiones_del_cronograma()
    {
        var sesion = await Sesion.NuevaAsync(fixture.Factory);
        static string Contenido(int veces) => string.Join('\n', Enumerable.Repeat("{{Cronograma}}", veces));

        (await sesion.Put("/api/v1/plantilla-contrato", new { contenido = Contenido(3) })).Ok();
        (await sesion.Put("/api/v1/plantilla-contrato", new { contenido = Contenido(4) }))
            .Falla(HttpStatusCode.BadRequest, "validacion");
        (await sesion.Post("/api/v1/plantilla-contrato/vista-previa", new { contenido = Contenido(4) }))
            .Falla(HttpStatusCode.BadRequest, "validacion");
    }

    private sealed class FabricaProduccion(string clave, string valor) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Prestamos", "Server=no-existe;Database=x");
            builder.UseSetting("Jwt:Key", "clave-solo-para-pruebas-automatizadas-0123456789");
            builder.UseSetting(clave, valor);
        }
    }
}
