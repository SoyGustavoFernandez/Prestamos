using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class TableroTests(ApiFixture fixture)
{
    [Fact]
    public async Task El_tablero_clasifica_cuotas_en_vencidas_hoy_y_proximas_con_sus_totales()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var cliente = await s.ClienteAsync(nombres: "Zoe");
        var prestamo = await s.PrestamoAsync(cliente, Diario(1000m, 10, entregaHaceDias: 3, tasa: null));
        await s.PrestamoAsync(await s.ClienteAsync(nombres: "Abel"), FechaLibre(500m, entregaHaceDias: 1, venceEnDias: 20));

        var t = (await s.Get("/api/v1/tablero")).Ok();

        t["fecha"].GetString().Should().Be(Hoy.ToString("yyyy-MM-dd"));
        t["vencidos"].EnumerateArray().Select(i => i.GetProperty("numeroCuota").GetInt32()).Should().Equal(1, 2);
        t["vencidos"][0].GetProperty("diasAtraso").GetInt32().Should().Be(2);
        t["vencidos"][0].GetProperty("totalCuotas").GetInt32().Should().Be(10);
        t["vencidos"][0].GetProperty("clienteNombre").GetString().Should().Be("Zoe Prueba Demo");
        t["hoy"].GetArrayLength().Should().Be(1);
        t["proximos"].GetArrayLength().Should().Be(7);
        t["proximos"].EnumerateArray().Select(i => i.GetProperty("fechaVencimiento").GetString())
            .Should().BeInAscendingOrder().And.NotContain(Hoy.AddDays(20).ToString("yyyy-MM-dd"));
        t["totales"].GetProperty("porCobrarHoy").GetDecimal().Should().Be(100m);
        t["totales"].GetProperty("totalVencido").GetDecimal().Should().Be(200m);
        t["totales"].GetProperty("capitalEnLaCalle").GetDecimal().Should().Be(1500m);
        t["totales"].GetProperty("cobradoHoy").GetDecimal().Should().Be(0m);

        (await s.PagarAsync(prestamo, 50m)).Ok(HttpStatusCode.Created);
        var despues = (await s.Get("/api/v1/tablero")).Ok();
        despues["totales"].GetProperty("cobradoHoy").GetDecimal().Should().Be(50m);
        despues["totales"].GetProperty("totalVencido").GetDecimal().Should().Be(150m);
        despues["vencidos"][0].GetProperty("saldo").GetDecimal().Should().Be(50m);
        despues["vencidos"][0].GetProperty("estadoCuota").GetString().Should().Be("Parcial");
    }

    [Fact]
    public async Task Un_tenant_vacio_tiene_un_tablero_vacio_y_los_prestamos_cerrados_no_aparecen()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var t = (await s.Get("/api/v1/tablero")).Ok();
        t["vencidos"].GetArrayLength().Should().Be(0);
        t["totales"].GetProperty("capitalEnLaCalle").GetDecimal().Should().Be(0);

        var prestamo = await s.PrestamoAsync(Diario(100m, 3, entregaHaceDias: 2, tasa: null));
        (await s.PagarAsync(prestamo, 100m)).Ok(HttpStatusCode.Created);
        var cerrado = (await s.Get("/api/v1/tablero")).Ok();
        cerrado["vencidos"].GetArrayLength().Should().Be(0);
        cerrado["totales"].GetProperty("capitalEnLaCalle").GetDecimal().Should().Be(0);
    }
}

[Collection("api")]
public class TokensApiTests(ApiFixture fixture)
{
    private HttpClient SinSesion() =>
        fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static async Task<Resp> ConToken(HttpClient http, string ruta, string token)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Get, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await Sesion.Leer(await http.SendAsync(peticion));
    }

    [Fact]
    public async Task Crear_un_token_lo_muestra_una_sola_vez_y_permite_leer_el_resumen()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var cliente = await s.ClienteAsync();
        await s.PrestamoAsync(cliente, Diario(100m, 5, entregaHaceDias: 2, tasa: null));

        var creado = (await s.Post("/api/v1/tokens-api", new { nombre = "Asistente" })).Ok(HttpStatusCode.Created);
        var token = creado["token"].GetString()!;
        token.Should().StartWith("pst_");
        creado["prefijo"].GetString().Should().NotBeNullOrEmpty();
        token.Should().StartWith(creado["prefijo"].GetString()!);

        var lista = (await s.Get("/api/v1/tokens-api")).Ok();
        lista.Json.GetArrayLength().Should().Be(1);
        lista.Json[0].TryGetProperty("token", out _).Should().BeFalse("el valor solo se muestra al crearlo");
        lista.Json[0].GetProperty("nombre").GetString().Should().Be("Asistente");

        var http = SinSesion();
        var resumen = (await ConToken(http, "/api/v1/resumen-diario?dias=3", token)).Ok();
        resumen["fecha"].GetString().Should().Be(Hoy.ToString("yyyy-MM-dd"));
        resumen["zonaHoraria"].GetString().Should().Be("America/Lima");
        resumen["vencidas"].GetArrayLength().Should().Be(1);
        resumen["hoy"].GetArrayLength().Should().Be(1);
        resumen["proximas"].GetArrayLength().Should().Be(3);
        resumen["prestamosActivos"].GetArrayLength().Should().Be(1);
        resumen["prestamosActivos"][0].GetProperty("saldoPendiente").GetDecimal().Should().Be(100m);
        resumen["totales"].GetProperty("totalVencido").GetDecimal().Should().Be(20m);

        (await ConToken(http, "/api/v1/resumen-diario?dias=0", token)).Ok()["proximas"].GetArrayLength().Should().Be(0);
        (await ConToken(http, "/api/v1/resumen-diario?dias=31", token)).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Get("/api/v1/tokens-api")).Ok().Json[0].GetProperty("ultimoUsoEn").ValueKind.Should().NotBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task El_token_solo_sirve_para_el_resumen_y_el_jwt_no_sirve_para_el_resumen()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var token = (await s.Post("/api/v1/tokens-api", new { nombre = "Solo resumen" })).Ok(HttpStatusCode.Created)["token"].GetString()!;
        var http = SinSesion();

        (await ConToken(http, "/api/v1/tablero", token)).Estado.Should().Be(HttpStatusCode.Unauthorized);
        (await ConToken(http, "/api/v1/clientes/00000000-0000-0000-0000-000000000001", token)).Estado.Should().Be(HttpStatusCode.Unauthorized);
        (await ConToken(http, "/api/v1/resumen-diario", s.Http.DefaultRequestHeaders.Authorization!.Parameter!)).Estado.Should().Be(HttpStatusCode.Unauthorized);
        (await ConToken(http, "/api/v1/resumen-diario", "pst_inventado")).Estado.Should().Be(HttpStatusCode.Unauthorized);
        (await http.GetAsync("/api/v1/resumen-diario")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ConToken(http, "/api/v1/tokens-api", token)).Estado.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Revocar_un_token_lo_deja_inservible_y_solo_su_tenant_puede_hacerlo()
    {
        var a = await Sesion.NuevaAsync(fixture.Factory);
        var b = await Sesion.NuevaAsync(fixture.Factory);
        var creado = (await a.Post("/api/v1/tokens-api", new { nombre = "Uno" })).Ok(HttpStatusCode.Created);
        var id = creado["id"].GetGuid();
        var token = creado["token"].GetString()!;

        (await b.Delete($"/api/v1/tokens-api/{id}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await b.Get("/api/v1/tokens-api")).Ok().Json.GetArrayLength().Should().Be(0);
        (await ConToken(SinSesion(), "/api/v1/resumen-diario", token)).Ok();

        (await a.Delete($"/api/v1/tokens-api/{id}")).Estado.Should().Be(HttpStatusCode.NoContent);
        (await ConToken(SinSesion(), "/api/v1/resumen-diario", token)).Falla(HttpStatusCode.Unauthorized, "no_autenticado");
        (await a.Get("/api/v1/tokens-api")).Ok().Json[0].GetProperty("revocadoEn").ValueKind.Should().NotBe(JsonValueKind.Null);
        (await a.Post("/api/v1/tokens-api", new { nombre = "" })).Falla(HttpStatusCode.BadRequest, "validacion");
    }

    [Fact]
    public async Task El_resumen_de_un_token_solo_incluye_datos_de_su_tenant()
    {
        var a = await Sesion.NuevaAsync(fixture.Factory);
        var b = await Sesion.NuevaAsync(fixture.Factory);
        await a.PrestamoAsync(Diario(100m, 5, entregaHaceDias: 1, tasa: null));
        var tokenB = (await b.Post("/api/v1/tokens-api", new { nombre = "B" })).Ok(HttpStatusCode.Created)["token"].GetString()!;

        var resumen = (await ConToken(SinSesion(), "/api/v1/resumen-diario", tokenB)).Ok();

        resumen["prestamosActivos"].GetArrayLength().Should().Be(0);
        resumen["totales"].GetProperty("capitalEnLaCalle").GetDecimal().Should().Be(0);
    }
}

[Collection("api")]
public class ContratosTests(ApiFixture fixture)
{
    private static readonly byte[] Pdf = [.. "%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF"u8];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46];

    private static async Task<Resp> Subir(Sesion s, Guid prestamoId, byte[] contenido, string nombre, string contentType = "application/octet-stream")
    {
        using var form = new MultipartFormDataContent();
        var parte = new ByteArrayContent(contenido);
        parte.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(parte, "archivo", nombre);
        return await Sesion.Leer(await s.Http.PostAsync($"/api/v1/prestamos/{prestamoId}/contrato/firmado", form));
    }

    [Fact]
    public async Task La_plantilla_nace_con_una_version_y_cada_cambio_crea_otra()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var inicial = (await s.Get("/api/v1/plantilla-contrato")).Ok();
        inicial["version"].GetInt32().Should().Be(1);
        inicial["marcadores"].GetArrayLength().Should().BeGreaterThan(5);
        inicial["contenido"].GetString().Should().Contain("{{");

        var nueva = (await s.Put("/api/v1/plantilla-contrato", new { contenido = "# Contrato\n\nCliente: {{Cliente.Nombre}}\n\n{{Cronograma}}" })).Ok();
        nueva["version"].GetInt32().Should().Be(2);

        var versiones = (await s.Get("/api/v1/plantilla-contrato/versiones")).Ok().Json.EnumerateArray().ToList();
        versiones.Select(v => v.GetProperty("version").GetInt32()).Should().BeEquivalentTo([1, 2]);
        versiones.Single(v => v.GetProperty("activa").GetBoolean()).GetProperty("version").GetInt32().Should().Be(2);

        (await s.Put("/api/v1/plantilla-contrato", new { contenido = "Hola {{Inventado}}" })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Put("/api/v1/plantilla-contrato", new { contenido = "" })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Put("/api/v1/plantilla-contrato", new { contenido = new string('a', 20001) })).Falla(HttpStatusCode.BadRequest, "validacion");

        var restaurada = (await s.Post("/api/v1/plantilla-contrato/restaurar")).Ok();
        restaurada["version"].GetInt32().Should().Be(3);
        restaurada["contenido"].GetString().Should().Be(inicial["contenido"].GetString());
    }

    [Fact]
    public async Task La_vista_previa_de_la_plantilla_devuelve_un_PDF()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var r = await s.Post("/api/v1/plantilla-contrato/vista-previa", new { contenido = "# Prueba\n\n**Negrita** {{Cliente.Nombre}}\n\n- uno\n- dos\n\n{{Cronograma}}" });

        r.Estado.Should().Be(HttpStatusCode.OK);
        r.Mensaje.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        System.Text.Encoding.ASCII.GetString(r.Bytes, 0, 5).Should().Be("%PDF-");
        (await s.Post("/api/v1/plantilla-contrato/vista-previa", new { contenido = "{{NoExiste}}" })).Falla(HttpStatusCode.BadRequest, "validacion");
    }

    [Fact]
    public async Task Genera_el_contrato_lo_descarga_y_adjunta_la_copia_firmada()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 12));
        var id = prestamo.GetProperty("id").GetGuid();

        (await s.Get($"/api/v1/prestamos/{id}/contrato/pdf")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await s.Get($"/api/v1/prestamos/{id}/contrato/firmado")).Estado.Should().Be(HttpStatusCode.NotFound);

        var contrato = (await s.Post($"/api/v1/prestamos/{id}/contrato/generar")).Ok();
        contrato["tienePdfGenerado"].GetBoolean().Should().BeTrue();
        contrato["plantillaVersionUsada"].GetInt32().Should().Be(1);
        contrato["tieneArchivoFirmado"].GetBoolean().Should().BeFalse();

        var pdf = await s.Http.GetAsync($"/api/v1/prestamos/{id}/contrato/pdf");
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        pdf.Content.Headers.ContentDisposition?.DispositionType.Should().Be("attachment");
        (await pdf.Content.ReadAsByteArrayAsync()).Length.Should().BeGreaterThan(1000);

        var firmado = (await Subir(s, id, Pdf, "firmado.pdf")).Ok();
        firmado["tieneArchivoFirmado"].GetBoolean().Should().BeTrue();
        firmado["archivoFirmadoTipo"].GetString().Should().Be("application/pdf");

        var descarga = await s.Http.GetAsync($"/api/v1/prestamos/{id}/contrato/firmado");
        descarga.StatusCode.Should().Be(HttpStatusCode.OK);
        descarga.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await descarga.Content.ReadAsByteArrayAsync()).Should().Equal(Pdf);

        var png = (await Subir(s, id, Png, "foto.bin", "text/plain")).Ok();
        png["archivoFirmadoTipo"].GetString().Should().Be("image/png");
        (await Subir(s, id, Jpg, "foto.jpg")).Ok()["archivoFirmadoTipo"].GetString().Should().Be("image/jpeg");

        var detalle = await s.DetalleAsync(id);
        detalle.GetProperty("contrato").GetProperty("tieneArchivoFirmado").GetBoolean().Should().BeTrue();
        detalle.GetProperty("eventos").EnumerateArray().Select(e => e.GetProperty("tipo").GetString())
            .Should().Contain(["ContratoGenerado", "ContratoAdjuntado"]);
    }

    [Fact]
    public async Task Valida_el_tipo_real_el_tamano_y_el_campo_del_archivo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var id = (await s.PrestamoAsync(Diario(100m, 4))).GetProperty("id").GetGuid();

        (await Subir(s, id, "<html>no soy pdf</html>"u8.ToArray(), "falso.pdf", "application/pdf")).Falla(HttpStatusCode.UnsupportedMediaType, "tipo_no_permitido");
        (await Subir(s, id, [], "vacio.pdf", "application/pdf")).Estado.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.UnsupportedMediaType);
        (await Subir(s, id, [.. Pdf, .. new byte[10 * 1024 * 1024]], "grande.pdf", "application/pdf")).Falla(HttpStatusCode.RequestEntityTooLarge, "archivo_muy_grande");

        using var sinCampo = new MultipartFormDataContent { { new ByteArrayContent(Pdf), "otro", "x.pdf" } };
        (await Sesion.Leer(await s.Http.PostAsync($"/api/v1/prestamos/{id}/contrato/firmado", sinCampo))).Falla(HttpStatusCode.BadRequest, "validacion");
        (await Sesion.Leer(await s.Http.PostAsync($"/api/v1/prestamos/{id}/contrato/firmado", JsonContent.Create(new { })))).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Get($"/api/v1/prestamos/{id}/contrato/firmado")).Estado.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task No_genera_contrato_de_un_prestamo_anulado()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(100m, 4));
        var id = prestamo.GetProperty("id").GetGuid();
        (await s.Post($"/api/v1/prestamos/{id}/anular", new { motivo = "Se canceló antes", version = prestamo.GetProperty("version").GetString() })).Ok();

        (await s.Post($"/api/v1/prestamos/{id}/contrato/generar")).Falla(HttpStatusCode.UnprocessableEntity, "prestamo_anulado");
    }
}
