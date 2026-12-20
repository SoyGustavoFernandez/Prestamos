using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Caso 15 de la especificación: un tenant no puede leer ni escribir datos de otro por ID (RN-01) → 404.</summary>
[Collection("api")]
public class AislamientoEndpointsTests(ApiFixture fixture)
{
    private static readonly byte[] Pdf = [.. "%PDF-1.4\n%%EOF"u8];

    [Fact]
    public async Task Un_tenant_recibe_404_al_leer_o_escribir_por_id_datos_de_otro()
    {
        var a = await Sesion.NuevaAsync(fixture.Factory, "Tenant A");
        var b = await Sesion.NuevaAsync(fixture.Factory, "Tenant B");

        var clienteA = await a.ClienteAsync();
        var prestamoA = await a.PrestamoAsync(clienteA, Diario(1000m, 10));
        var prestamoId = prestamoA.GetProperty("id").GetGuid();
        var cuotaId = prestamoA.GetProperty("cuotas")[0].GetProperty("id").GetGuid();
        var pagado = (await a.PagarAsync(prestamoA, 20m)).Ok(HttpStatusCode.Created);
        var pagoId = pagado["pago"].GetProperty("id").GetGuid();
        var version = pagado["prestamo"].GetProperty("version").GetString();
        (await a.Post($"/api/v1/prestamos/{prestamoId}/contrato/generar")).Ok();
        using (var form = new MultipartFormDataContent())
        {
            var parte = new ByteArrayContent(Pdf);
            parte.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(parte, "archivo", "f.pdf");
            (await a.Http.PostAsync($"/api/v1/prestamos/{prestamoId}/contrato/firmado", form)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var tokenA = (await a.Post("/api/v1/tokens-api", new { nombre = "A" })).Ok(HttpStatusCode.Created)["id"].GetGuid();
        var libreA = await a.PrestamoAsync(FechaLibre(500m, venceEnDias: 5));
        var libreId = libreA.GetProperty("id").GetGuid();
        var nuevaFecha = Hoy.AddDays(30).ToString("yyyy-MM-dd");

        // Lecturas
        (await b.Get($"/api/v1/clientes/{clienteA}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Get($"/api/v1/prestamos/{prestamoId}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Get($"/api/v1/prestamos/{prestamoId}/contrato/pdf")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Get($"/api/v1/prestamos/{prestamoId}/contrato/firmado")).Falla(HttpStatusCode.NotFound, "no_encontrado");

        // Escrituras
        (await b.Put($"/api/v1/clientes/{clienteA}", ClienteBody(DniNuevo()))).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/clientes/{clienteA}/desactivar")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/clientes/{clienteA}/activar")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/anular", new { motivo = "Intento ajeno", version })).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/pagos/vista-previa", new { monto = 10m })).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.PagarAsync(prestamoA, 10m, version: version)).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/pagos/{pagoId}/anular", new { motivo = "Intento ajeno", version })).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{libreId}/prorroga/vista-previa", new { })).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{libreId}/prorroga", new
        {
            idempotencyKey = Guid.NewGuid(), version = libreA.GetProperty("version").GetString(), fechaPago = Hoy.ToString("yyyy-MM-dd"), medio = "Efectivo",
        })).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/renovacion/vista-previa", new { nuevo = Diario(5000m, 5) })).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/renovacion", new { idempotencyKey = Guid.NewGuid(), version, nuevo = Diario(5000m, 5) }))
            .Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Put($"/api/v1/prestamos/{prestamoId}/cuotas/{cuotaId}/fecha", new { nuevaFecha, motivo = "Intento ajeno", version }))
            .Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/cuotas/{cuotaId}/recordatorio")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post($"/api/v1/prestamos/{prestamoId}/contrato/generar")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        using (var form = new MultipartFormDataContent())
        {
            var parte = new ByteArrayContent(Pdf);
            parte.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(parte, "archivo", "f.pdf");
            (await Sesion.Leer(await b.Http.PostAsync($"/api/v1/prestamos/{prestamoId}/contrato/firmado", form))).Falla(HttpStatusCode.NotFound, "no_encontrado");
        }

        (await b.Delete($"/api/v1/tokens-api/{tokenA}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Post("/api/v1/prestamos", new Dictionary<string, object?>
        {
            ["clienteId"] = clienteA, ["capital"] = 100m, ["tipoInteres"] = "SinInteres", ["modalidad"] = "Diario", ["numeroCuotas"] = 3,
            ["fechaEntrega"] = Hoy.ToString("yyyy-MM-dd"),
        })).Estado.Should().Be(HttpStatusCode.NotFound);

        // Nada cambió para A y B no ve nada.
        var intacto = await a.DetalleAsync(prestamoId);
        intacto.GetProperty("estado").GetString().Should().Be("Activo");
        intacto.GetProperty("pagos").GetArrayLength().Should().Be(1);
        intacto.GetProperty("version").GetString().Should().Be(version);
        (await a.Get($"/api/v1/clientes/{clienteA}")).Ok()["activo"].GetBoolean().Should().BeTrue();
        (await b.Get("/api/v1/prestamos")).Ok()["total"].GetInt32().Should().Be(0);
        (await b.Post("/api/v1/clientes/buscar", new { })).Ok()["total"].GetInt32().Should().Be(0);
        (await b.Get("/api/v1/tablero")).Ok()["vencidos"].GetArrayLength().Should().Be(0);
        (await b.Get("/api/v1/tokens-api")).Ok().Json.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task La_configuracion_plantillas_y_codigos_son_independientes_por_tenant()
    {
        var a = await Sesion.NuevaAsync(fixture.Factory, "Tenant A");
        var b = await Sesion.NuevaAsync(fixture.Factory, "Tenant B");

        await a.Put("/api/v1/configuracion", new
        {
            nombreNegocio = "Solo A", tasasDisponibles = new[] { 0.30m }, pasoRedondeo = 0.01m, zonaHoraria = "America/Lima",
            periodoProrrogaFechaLibreMeses = 3, diasAvisoPrevio = 2,
        });
        await a.Put("/api/v1/plantillas-mensaje/VenceHoy", new { contenido = "Mensaje solo de A {{Cliente.Nombre}}" });
        await a.Put("/api/v1/plantilla-contrato", new { contenido = "Contrato solo de A" });
        var pa = await a.PrestamoAsync(Diario(100m, 3, tasa: 0.30m));
        var pb = await b.PrestamoAsync(Diario(100m, 3));

        pa.GetProperty("codigo").GetString().Should().Be("P-000001");
        pb.GetProperty("codigo").GetString().Should().Be("P-000001", "cada tenant tiene su propio correlativo");
        (await b.Get("/api/v1/configuracion")).Ok()["nombreNegocio"].GetString().Should().NotBe("Solo A");
        (await b.Get("/api/v1/plantilla-contrato")).Ok()["contenido"].GetString().Should().NotBe("Contrato solo de A");
        (await b.Get("/api/v1/plantillas-mensaje")).Ok().Json.EnumerateArray()
            .Single(p => p.GetProperty("tipo").GetString() == "VenceHoy").GetProperty("esPredeterminada").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Todos_los_endpoints_de_negocio_exigen_autenticacion()
    {
        var anonimo = fixture.Factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var id = Guid.NewGuid();
        var lecturas = new[]
        {
            "/api/v1/configuracion", "/api/v1/plantillas-mensaje", "/api/v1/clientes/" + id, "/api/v1/prestamos", "/api/v1/prestamos/" + id,
            "/api/v1/prestamos/" + id + "/contrato/pdf", "/api/v1/plantilla-contrato", "/api/v1/plantilla-contrato/versiones", "/api/v1/tablero",
            "/api/v1/tokens-api", "/api/v1/resumen-diario",
        };
        foreach (var ruta in lecturas)
        {
            (await anonimo.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, ruta);
        }

        var escrituras = new[]
        {
            "/api/v1/clientes", "/api/v1/clientes/buscar", "/api/v1/prestamos", "/api/v1/prestamos/vista-previa", "/api/v1/prestamos/" + id + "/pagos",
            "/api/v1/prestamos/" + id + "/prorroga", "/api/v1/prestamos/" + id + "/renovacion", "/api/v1/tokens-api", "/api/v1/plantilla-contrato/vista-previa",
        };
        foreach (var ruta in escrituras)
        {
            (await anonimo.PostAsJsonAsyncCompat(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized, ruta);
        }
    }
}

internal static class HttpClientExtensiones
{
    public static Task<HttpResponseMessage> PostAsJsonAsyncCompat(this HttpClient http, string ruta) =>
        http.PostAsync(ruta, new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
}
