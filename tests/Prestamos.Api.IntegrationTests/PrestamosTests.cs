using System.Net;
using System.Text.Json;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class PrestamosTests(ApiFixture fixture)
{
    private static Guid Id(JsonElement e) => e.GetProperty("id").GetGuid();

    [Fact]
    public async Task La_vista_previa_coincide_con_lo_guardado()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var condiciones = Diario(1000m, 30);

        var previa = (await s.Post("/api/v1/prestamos/vista-previa", condiciones)).Ok();
        var prestamo = await s.PrestamoAsync(condiciones);

        previa["total"].GetDecimal().Should().Be(1150m);
        previa["interesTotal"].GetDecimal().Should().Be(150m);
        previa["montoCuota"].GetDecimal().Should().Be(38.34m);
        previa["montoUltimaCuota"].GetDecimal().Should().Be(38.14m);
        previa["efectivoEntregado"].GetDecimal().Should().Be(1000m);
        previa["esPagoUnico"].GetBoolean().Should().BeFalse();
        previa["fechaPrimeraCuota"].GetString().Should().Be(Hoy.AddDays(1).ToString("yyyy-MM-dd"));

        var guardadas = prestamo.GetProperty("cuotas").EnumerateArray().ToList();
        var previstas = previa["cuotas"].EnumerateArray().ToList();
        guardadas.Should().HaveCount(30);
        for (var i = 0; i < 30; i++)
        {
            foreach (var (previsto, guardado) in new[] { ("monto", "monto"), ("montoCapital", "montoCapital"), ("montoInteres", "montoInteres") })
            {
                previstas[i].GetProperty(previsto).GetDecimal().Should().Be(guardadas[i].GetProperty(guardado).GetDecimal());
            }

            previstas[i].GetProperty("fechaVencimiento").GetString().Should().Be(guardadas[i].GetProperty("fechaVencimiento").GetString());
        }
    }

    [Fact]
    public async Task Crea_un_prestamo_con_codigo_correlativo_y_detalle_completo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var cliente = await s.ClienteAsync();

        var uno = await s.PrestamoAsync(cliente, Diario(1000m, 30));
        var dos = await s.PrestamoAsync(cliente, Diario(500m, 10));

        uno.GetProperty("codigo").GetString().Should().Be("P-000001");
        dos.GetProperty("codigo").GetString().Should().Be("P-000002");
        uno.GetProperty("estado").GetString().Should().Be("Activo");
        uno.GetProperty("saldoPendiente").GetDecimal().Should().Be(1150m);
        uno.GetProperty("capitalPendiente").GetDecimal().Should().Be(1000m);
        uno.GetProperty("interesPendiente").GetDecimal().Should().Be(150m);
        uno.GetProperty("montoSugerido").GetDecimal().Should().Be(38.34m);
        uno.GetProperty("totalCuotas").GetInt32().Should().Be(30);
        uno.GetProperty("numeroCuotas").GetInt32().Should().Be(30);
        uno.GetProperty("version").GetString().Should().NotBeNullOrEmpty();
        uno.GetProperty("cliente").GetProperty("id").GetGuid().Should().Be(cliente);
        uno.GetProperty("contrato").ValueKind.Should().Be(JsonValueKind.Null);
        uno.GetProperty("prestamoOrigenId").ValueKind.Should().Be(JsonValueKind.Null);
        uno.GetProperty("acciones").GetProperty("puedeRegistrarPago").GetBoolean().Should().BeTrue();
        uno.GetProperty("acciones").GetProperty("puedeProrrogar").GetBoolean().Should().BeFalse();
        uno.GetProperty("acciones").GetProperty("puedeRenovar").GetBoolean().Should().BeTrue();
        uno.GetProperty("acciones").GetProperty("puedeAnular").GetBoolean().Should().BeTrue();
        uno.GetProperty("eventos").EnumerateArray().Select(e => e.GetProperty("tipo").GetString()).Should().Equal("Creado");
        uno.GetProperty("cuotas").EnumerateArray().Should().OnlyContain(c => c.GetProperty("estado").GetString() == "Pendiente");

        (await s.Get($"/api/v1/clientes/{cliente}")).Ok()["totales"].GetProperty("prestamosVigentes").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task Valida_las_condiciones_con_errores_por_campo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var cliente = await s.ClienteAsync();

        var r = (await s.Post("/api/v1/prestamos", new
        {
            clienteId = cliente,
            capital = 0,
            modalidad = "FechaLibre",
            numeroCuotas = 3,
            fechaEntrega = Hoy.AddDays(5).ToString("yyyy-MM-dd"),
        })).Falla(HttpStatusCode.BadRequest, "validacion");

        r["errors"].EnumerateObject().Select(p => p.Name).Should()
            .Contain(["capital", "tipoInteres", "numeroCuotas", "fechaEntrega", "fechaPrimeraCuota"]);

        var manual = (await s.Post("/api/v1/prestamos/vista-previa", new
        {
            capital = 1000m,
            tipoInteres = "Manual",
            totalManual = 900m,
            montoCuotaManual = 100m,
            modalidad = "Mensual",
            reglaMensual = "DiaFijo",
            numeroCuotas = 3,
            fechaEntrega = Hoy.ToString("yyyy-MM-dd"),
        })).Falla(HttpStatusCode.BadRequest, "validacion");
        manual["errors"].EnumerateObject().Select(p => p.Name).Should().Contain(["totalManual", "diaPagoMensual"]);

        (await s.Post("/api/v1/prestamos/vista-previa", new { capital = 1, tipoInteres = "Otro" })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Post("/api/v1/prestamos", new { clienteId = Guid.NewGuid() })).Estado.Should().Be(HttpStatusCode.BadRequest);
        (await s.Post("/api/v1/prestamos", Diario())).Falla(HttpStatusCode.BadRequest, "validacion");
    }

    [Fact]
    public async Task Un_redondeo_que_deja_la_ultima_cuota_en_cero_se_bloquea_con_sugerencia()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var config = (await s.Get("/api/v1/configuracion")).Ok().Json;
        await s.Put("/api/v1/configuracion", new
        {
            nombreNegocio = "Demo",
            tasasDisponibles = new[] { 0.15m },
            pasoRedondeo = 1.00m,
            zonaHoraria = "America/Lima",
            periodoProrrogaFechaLibreMeses = 1,
            diasAvisoPrevio = 1,
        });

        var r = (await s.Post("/api/v1/prestamos/vista-previa", Diario(100m, 30, tasa: null))).Falla(HttpStatusCode.UnprocessableEntity, "redondeo_invalido");

        r["sugerencia"].GetString().Should().NotBeNullOrEmpty();
        r["detail"].GetString().Should().NotBeNullOrEmpty();
        var cliente = await s.ClienteAsync();
        var cuerpo = new Dictionary<string, object?> { ["clienteId"] = cliente };
        foreach (var p in JsonSerializer.SerializeToElement(Diario(100m, 30, tasa: null)).EnumerateObject())
        {
            cuerpo[p.Name] = p.Value;
        }

        (await s.Post("/api/v1/prestamos", cuerpo)).Falla(HttpStatusCode.UnprocessableEntity, "redondeo_invalido");
        (await s.Get("/api/v1/prestamos")).Ok()["total"].GetInt32().Should().Be(0);
        _ = config;
    }

    [Fact]
    public async Task Mensual_ajusta_el_dia_y_calcula_la_primera_fecha_por_defecto()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var fin = (await s.Post("/api/v1/prestamos/vista-previa", new
        {
            capital = 1000m, tipoInteres = "SinInteres", modalidad = "Mensual", reglaMensual = "FinDeMes", numeroCuotas = 3,
            fechaEntrega = "2026-01-10",
        })).Ok();
        fin["cuotas"].EnumerateArray().Select(c => c.GetProperty("fechaVencimiento").GetString())
            .Should().Equal("2026-02-28", "2026-03-31", "2026-04-30");

        var dia31 = (await s.Post("/api/v1/prestamos/vista-previa", new
        {
            capital = 1000m, tipoInteres = "SinInteres", modalidad = "Mensual", reglaMensual = "DiaFijo", diaPagoMensual = 31, numeroCuotas = 3,
            fechaEntrega = "2026-01-10", fechaPrimeraCuota = "2026-01-20",
        })).Ok();
        dia31["fechaPrimeraCuota"].GetString().Should().Be("2026-01-31", "se ajusta al día fijo del mismo mes");
        dia31["cuotas"].EnumerateArray().Select(c => c.GetProperty("fechaVencimiento").GetString())
            .Should().Equal("2026-01-31", "2026-02-28", "2026-03-31");

        var unica = (await s.Post("/api/v1/prestamos/vista-previa", new
        {
            capital = 1000m, tipoInteres = "SinInteres", modalidad = "Mensual", reglaMensual = "FinDeMes", numeroCuotas = 1,
            fechaEntrega = "2026-01-10",
        })).Ok();
        unica["esPagoUnico"].GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Lista_y_filtra_prestamos()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var a = await s.ClienteAsync();
        var b = await s.ClienteAsync();
        var atrasado = await s.PrestamoAsync(a, Diario(100m, 10, entregaHaceDias: 3, tasa: null));
        var al_dia = await s.PrestamoAsync(b, Diario(200m, 10, tasa: null));
        var libre = await s.PrestamoAsync(b, FechaLibre(300m));
        var anulado = await s.PrestamoAsync(b, Diario(50m, 5));
        (await s.Post($"/api/v1/prestamos/{Id(anulado)}/anular", new { motivo = "error", version = anulado.GetProperty("version").GetString() })).Ok();

        async Task<string[]> Codigos(string query) =>
            [.. (await s.Get("/api/v1/prestamos" + query)).Ok()["items"].EnumerateArray().Select(x => x.GetProperty("codigo").GetString()!)];

        (await Codigos(string.Empty)).Should().Equal("P-000004", "P-000002", "P-000001", "P-000003");
        (await Codigos("?estado=Activo&estado=Anulado")).Should().HaveCount(4);
        (await Codigos("?estado=Anulado")).Should().Equal("P-000004");
        (await Codigos($"?clienteId={a}")).Should().Equal("P-000001");
        (await Codigos("?modalidad=FechaLibre")).Should().Equal("P-000003");
        (await Codigos("?atrasado=true")).Should().Equal("P-000001");
        (await Codigos("?atrasado=false&estado=Activo")).Should().Equal("P-000002", "P-000003");
        (await Codigos("?codigo=000002")).Should().Equal("P-000002");
        (await Codigos("?page=2&pageSize=3")).Should().Equal("P-000003");
        (await s.Get("/api/v1/prestamos?estado=Inexistente")).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Get("/api/v1/prestamos?pageSize=0")).Falla(HttpStatusCode.BadRequest, "validacion");

        var fila = (await s.Get($"/api/v1/prestamos?clienteId={a}")).Ok()["items"][0];
        fila.GetProperty("estaAtrasado").GetBoolean().Should().BeTrue();
        fila.GetProperty("diasAtraso").GetInt32().Should().Be(2);
        fila.GetProperty("montoVencido").GetDecimal().Should().Be(20m);
        fila.GetProperty("saldoPendiente").GetDecimal().Should().Be(100m);
        fila.GetProperty("cuotasPagadas").GetInt32().Should().Be(0);
        fila.GetProperty("totalCuotas").GetInt32().Should().Be(10);
        fila.GetProperty("clienteNombre").GetString().Should().Be("Ana Prueba Demo");
        _ = (al_dia, libre);
    }

    [Fact]
    public async Task Anular_exige_version_motivo_y_ausencia_de_pagos()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(100m, 4));
        var ruta = $"/api/v1/prestamos/{Id(prestamo)}/anular";
        var version = prestamo.GetProperty("version").GetString();

        (await s.Post(ruta, new { motivo = "ok", version })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Post(ruta, new { motivo = "Error de registro", version = "AAAAAAAAB9E=" })).Falla(HttpStatusCode.Conflict, "concurrencia");

        var anulado = (await s.Post(ruta, new { motivo = "Error de registro", version })).Ok();
        anulado["estado"].GetString().Should().Be("Anulado");
        anulado["saldoPendiente"].GetDecimal().Should().Be(0);
        anulado["cuotas"].EnumerateArray().Should().OnlyContain(c => c.GetProperty("estado").GetString() == "Anulada");
        anulado["acciones"].GetProperty("puedeAnular").GetBoolean().Should().BeFalse();
        (await s.Post(ruta, new { motivo = "Error de registro", version = anulado["version"].GetString() }))
            .Falla(HttpStatusCode.UnprocessableEntity, "prestamo_no_vigente");

        var conPagos = await s.PrestamoAsync(Diario(100m, 4));
        (await s.PagarAsync(conPagos, 10m)).Ok(HttpStatusCode.Created);
        var actual = await s.DetalleAsync(Id(conPagos));
        (await s.Post($"/api/v1/prestamos/{Id(conPagos)}/anular", new { motivo = "Error de registro", version = actual.GetProperty("version").GetString() }))
            .Falla(HttpStatusCode.UnprocessableEntity, "prestamo_con_pagos");
    }

    [Fact]
    public async Task Un_id_inexistente_o_mal_formado_responde_404()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        (await s.Get($"/api/v1/prestamos/{Guid.NewGuid()}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await s.Get($"/api/v1/clientes/{Guid.NewGuid()}")).Falla(HttpStatusCode.NotFound, "no_encontrado");
        (await s.Get("/api/v1/prestamos/no-es-guid")).Estado.Should().Be(HttpStatusCode.NotFound);
    }
}
