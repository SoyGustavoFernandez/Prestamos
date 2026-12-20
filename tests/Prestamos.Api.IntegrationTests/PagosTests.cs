using System.Net;
using System.Text.Json;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

[Collection("api")]
public class PagosTests(ApiFixture fixture)
{
    private static Guid Id(JsonElement e) => e.GetProperty("id").GetGuid();

    private static string Ruta(JsonElement prestamo, string sufijo = "") => $"/api/v1/prestamos/{Id(prestamo)}{sufijo}";

    [Fact]
    public async Task Un_pago_parcial_paga_primero_interes_y_deja_la_cuota_Parcial()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));

        var previa = (await s.Post(Ruta(prestamo, "/pagos/vista-previa"), new { monto = 10m })).Ok();
        previa["saldoAntes"].GetDecimal().Should().Be(1150m);
        previa["saldoDespues"].GetDecimal().Should().Be(1140m);
        previa["cancelaPrestamo"].GetBoolean().Should().BeFalse();
        var aplicacion = previa["aplicaciones"][0];
        aplicacion.GetProperty("montoInteres").GetDecimal().Should().Be(5m);
        aplicacion.GetProperty("montoCapital").GetDecimal().Should().Be(5m);
        aplicacion.GetProperty("estadoResultante").GetString().Should().Be("Parcial");

        var r = (await s.PagarAsync(prestamo, 10m)).Ok(HttpStatusCode.Created);

        r["pago"].GetProperty("tipo").GetString().Should().Be("Normal");
        r["pago"].GetProperty("puedeAnular").GetBoolean().Should().BeTrue();
        r["pago"].GetProperty("aplicaciones").GetArrayLength().Should().Be(1);
        var detalle = r["prestamo"];
        detalle.GetProperty("saldoPendiente").GetDecimal().Should().Be(1140m);
        detalle.GetProperty("capitalPendiente").GetDecimal().Should().Be(995m);
        detalle.GetProperty("interesPendiente").GetDecimal().Should().Be(145m);
        detalle.GetProperty("totalPagado").GetDecimal().Should().Be(10m);
        detalle.GetProperty("interesCobrado").GetDecimal().Should().Be(5m);
        detalle.GetProperty("cuotas")[0].GetProperty("estado").GetString().Should().Be("Parcial");
        detalle.GetProperty("montoSugerido").GetDecimal().Should().Be(28.34m);
        detalle.GetProperty("eventos").EnumerateArray().Select(e => e.GetProperty("tipo").GetString()).Should().Contain("PagoRegistrado");
        detalle.GetProperty("version").GetString().Should().NotBe(prestamo.GetProperty("version").GetString());
    }

    [Fact]
    public async Task Un_pago_mayor_a_la_cuota_adelanta_las_siguientes_y_cancelar_cierra_el_prestamo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));

        var r = (await s.PagarAsync(prestamo, 100m)).Ok(HttpStatusCode.Created);
        var aplicaciones = r["pago"].GetProperty("aplicaciones").EnumerateArray().ToList();
        aplicaciones.Select(a => a.GetProperty("numeroCuota").GetInt32()).Should().Equal(1, 2, 3);
        aplicaciones.Sum(a => a.GetProperty("montoInteres").GetDecimal() + a.GetProperty("montoCapital").GetDecimal()).Should().Be(100m);
        r["prestamo"].GetProperty("cuotas").EnumerateArray().Take(3).Select(c => c.GetProperty("estado").GetString())
            .Should().Equal("Pagada", "Pagada", "Parcial");

        var actual = r["prestamo"];
        var final = (await s.PagarAsync(actual, 1050m)).Ok(HttpStatusCode.Created);
        final["prestamo"].GetProperty("estado").GetString().Should().Be("Cancelado");
        final["prestamo"].GetProperty("saldoPendiente").GetDecimal().Should().Be(0);
        final["prestamo"].GetProperty("acciones").GetProperty("puedeRegistrarPago").GetBoolean().Should().BeFalse();

        (await s.PagarAsync(final["prestamo"], 1m)).Estado.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Rechaza_pagos_que_exceden_el_saldo_o_con_datos_invalidos()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(100m, 4, tasa: null));

        (await s.PagarAsync(prestamo, 100.01m)).Falla(HttpStatusCode.UnprocessableEntity, "pago_excede_saldo");
        (await s.PagarAsync(prestamo, 0m)).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.PagarAsync(prestamo, 10m, fecha: Hoy.AddDays(1).ToString("yyyy-MM-dd"))).Estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await s.PagarAsync(prestamo, 10m, fecha: Hoy.AddDays(-1).ToString("yyyy-MM-dd"))).Estado.Should().Be(HttpStatusCode.UnprocessableEntity);

        var medioInvalido = await s.Post(Ruta(prestamo, "/pagos"), new
        {
            idempotencyKey = Guid.NewGuid(), version = prestamo.GetProperty("version").GetString(), monto = 10m,
            fechaPago = Hoy.ToString("yyyy-MM-dd"), medio = "LiquidacionRenovacion",
        });
        medioInvalido.Estado.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity);
        (await s.Post(Ruta(prestamo, "/pagos"), new { monto = 5m })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.DetalleAsync(Id(prestamo))).GetProperty("pagos").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Reintentar_con_la_misma_clave_devuelve_el_resultado_original_sin_duplicar()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));
        var clave = Guid.NewGuid();

        var primero = (await s.PagarAsync(prestamo, 40m, clave)).Ok(HttpStatusCode.Created);
        var reintento = (await s.PagarAsync(prestamo, 40m, clave)).Ok(HttpStatusCode.OK);

        reintento["pago"].GetProperty("id").GetGuid().Should().Be(primero["pago"].GetProperty("id").GetGuid());
        reintento["prestamo"].GetProperty("saldoPendiente").GetDecimal().Should().Be(1110m);
        (await s.PagarAsync(prestamo, 41m, clave)).Falla(HttpStatusCode.Conflict, "idempotencia_conflicto");
        (await s.DetalleAsync(Id(prestamo))).GetProperty("pagos").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Una_version_vieja_es_un_conflicto_de_concurrencia()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));
        (await s.PagarAsync(prestamo, 10m)).Ok(HttpStatusCode.Created);

        var r = (await s.PagarAsync(prestamo, 10m)).Falla(HttpStatusCode.Conflict, "concurrencia");

        r["correlationId"].GetString().Should().NotBeNullOrEmpty();
        (await s.DetalleAsync(Id(prestamo))).GetProperty("pagos").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Dos_pagos_simultaneos_con_la_misma_version_solo_registran_uno()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => s.PagarAsync(prestamo, 30m)));

        respuestas.Count(r => r.Estado == HttpStatusCode.Created).Should().Be(1);
        respuestas.Where(r => r.Estado != HttpStatusCode.Created).Should().OnlyContain(r => r.Estado == HttpStatusCode.Conflict && r.Code == "concurrencia");
        var detalle = await s.DetalleAsync(Id(prestamo));
        detalle.GetProperty("pagos").GetArrayLength().Should().Be(1);
        detalle.GetProperty("saldoPendiente").GetDecimal().Should().Be(1120m);
    }

    [Fact]
    public async Task Dos_pagos_simultaneos_con_la_misma_clave_se_resuelven_como_uno_y_su_reintento()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));
        var clave = Guid.NewGuid();

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => s.PagarAsync(prestamo, 30m, clave)));

        respuestas.Should().OnlyContain(r => r.Estado == HttpStatusCode.Created || r.Estado == HttpStatusCode.OK);
        respuestas.Select(r => r["pago"].GetProperty("id").GetGuid()).Distinct().Should().HaveCount(1);
        (await s.DetalleAsync(Id(prestamo))).GetProperty("pagos").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task Anular_un_pago_revierte_la_aplicacion_y_conserva_el_historial()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));
        var pagado = (await s.PagarAsync(prestamo, 100m)).Ok(HttpStatusCode.Created);
        var pagoId = pagado["pago"].GetProperty("id").GetGuid();
        var ruta = Ruta(prestamo, $"/pagos/{pagoId}/anular");
        var version = pagado["prestamo"].GetProperty("version").GetString();

        (await s.Post(ruta, new { motivo = "x", version })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Post(ruta, new { motivo = "Monto mal digitado", version = "AAAAAAAAB9E=" })).Falla(HttpStatusCode.Conflict, "concurrencia");

        var r = (await s.Post(ruta, new { motivo = "Monto mal digitado", version })).Ok();

        r["saldoPendiente"].GetDecimal().Should().Be(1150m);
        r["cuotas"].EnumerateArray().Should().OnlyContain(c => c.GetProperty("estado").GetString() == "Pendiente");
        var pago = r["pagos"][0];
        pago.GetProperty("anulado").GetBoolean().Should().BeTrue();
        pago.GetProperty("motivoAnulacion").GetString().Should().Be("Monto mal digitado");
        pago.GetProperty("puedeAnular").GetBoolean().Should().BeFalse();
        r["totalPagado"].GetDecimal().Should().Be(0);
        r["eventos"].EnumerateArray().Select(e => e.GetProperty("tipo").GetString()).Should().Contain("PagoAnulado");

        (await s.Post(ruta, new { motivo = "Monto mal digitado", version = r["version"].GetString() }))
            .Falla(HttpStatusCode.UnprocessableEntity, "pago_no_anulable");
        (await s.Post(Ruta(prestamo, $"/pagos/{Guid.NewGuid()}/anular"), new { motivo = "Monto mal digitado", version = r["version"].GetString() }))
            .Falla(HttpStatusCode.NotFound, "no_encontrado");
    }

    [Fact]
    public async Task Anular_un_pago_anterior_deja_intactos_los_posteriores()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(1000m, 30));
        var uno = (await s.PagarAsync(prestamo, 38.34m)).Ok(HttpStatusCode.Created);
        var dos = (await s.PagarAsync(uno["prestamo"], 10m)).Ok(HttpStatusCode.Created);

        var pagos = dos["prestamo"].GetProperty("pagos").EnumerateArray().ToList();
        pagos[0].GetProperty("puedeAnular").GetBoolean().Should().BeTrue();
        pagos[1].GetProperty("puedeAnular").GetBoolean().Should().BeTrue();
        var primero = pagos[1].GetProperty("id").GetGuid();

        var r = (await s.Post(Ruta(prestamo, $"/pagos/{primero}/anular"), new { motivo = "Corrección de orden", version = dos["prestamo"].GetProperty("version").GetString() })).Ok();
        r["saldoPendiente"].GetDecimal().Should().Be(1140m);
        r["totalPagado"].GetDecimal().Should().Be(10m);
    }

    [Fact]
    public async Task Corregir_la_fecha_de_una_cuota_exige_motivo_y_deja_la_original()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(Diario(100m, 5, tasa: null));
        var cuota = prestamo.GetProperty("cuotas")[2];
        var cuotaId = cuota.GetProperty("id").GetGuid();
        var ruta = Ruta(prestamo, $"/cuotas/{cuotaId}/fecha");
        var nueva = Hoy.AddDays(20).ToString("yyyy-MM-dd");
        var version = prestamo.GetProperty("version").GetString();

        (await s.Put(ruta, new { nuevaFecha = nueva, motivo = "", version })).Falla(HttpStatusCode.BadRequest, "validacion");
        (await s.Put(ruta, new { nuevaFecha = cuota.GetProperty("fechaVencimiento").GetString(), motivo = "Misma fecha", version }))
            .Estado.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.UnprocessableEntity);

        var r = (await s.Put(ruta, new { nuevaFecha = nueva, motivo = "Pedido del cliente", version })).Ok();

        var editada = r["cuotas"][2];
        editada.GetProperty("fechaVencimiento").GetString().Should().Be(nueva);
        editada.GetProperty("fechaVencimientoOriginal").GetString().Should().Be(cuota.GetProperty("fechaVencimiento").GetString());
        r["eventos"].EnumerateArray().Select(e => e.GetProperty("tipo").GetString()).Should().Contain("FechaCorregida");

        var pagada = (await s.PagarAsync(r.Json, 20m)).Ok(HttpStatusCode.Created);
        var primera = pagada["prestamo"].GetProperty("cuotas")[0].GetProperty("id").GetGuid();
        (await s.Put(Ruta(prestamo, $"/cuotas/{primera}/fecha"), new { nuevaFecha = nueva, motivo = "Ya pagada", version = pagada["prestamo"].GetProperty("version").GetString() }))
            .Falla(HttpStatusCode.UnprocessableEntity, "cuota_no_corregible");
    }

    [Fact]
    public async Task El_recordatorio_arma_el_mensaje_de_WhatsApp_segun_la_fecha_y_deja_evento()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var cliente = await s.ClienteAsync(telefono: "987654321", nombres: "Rosa");
        var prestamo = await s.PrestamoAsync(cliente, Diario(100m, 6, entregaHaceDias: 3, tasa: null));
        var cuotas = prestamo.GetProperty("cuotas").EnumerateArray().ToList();

        var vencida = (await s.Post(Ruta(prestamo, $"/cuotas/{cuotas[0].GetProperty("id").GetGuid()}/recordatorio"))).Ok();
        vencida["tipo"].GetString().Should().Be("Vencido");
        vencida["telefono"].GetString().Should().Be("51987654321");
        vencida["url"].GetString().Should().StartWith("https://wa.me/51987654321?text=");
        vencida["mensaje"].GetString().Should().Contain("Rosa");

        (await s.Post(Ruta(prestamo, $"/cuotas/{cuotas[2].GetProperty("id").GetGuid()}/recordatorio"))).Ok()["tipo"].GetString().Should().Be("VenceHoy");
        (await s.Post(Ruta(prestamo, $"/cuotas/{cuotas[3].GetProperty("id").GetGuid()}/recordatorio"))).Ok()["tipo"].GetString().Should().Be("ProximoAVencer");
        (await s.DetalleAsync(Id(prestamo))).GetProperty("eventos").EnumerateArray().Count(e => e.GetProperty("tipo").GetString() == "RecordatorioAbierto").Should().Be(3);

        var pagada = (await s.PagarAsync(prestamo, 100m)).Ok(HttpStatusCode.Created);
        (await s.Post(Ruta(prestamo, $"/cuotas/{cuotas[0].GetProperty("id").GetGuid()}/recordatorio"))).Falla(HttpStatusCode.UnprocessableEntity, "cuota_sin_saldo");
        _ = pagada;
    }
}

[Collection("api")]
public class ProrrogaRenovacionTests(ApiFixture fixture)
{
    private static Guid Id(JsonElement e) => e.GetProperty("id").GetGuid();

    private static string Ruta(JsonElement prestamo, string sufijo = "") => $"/api/v1/prestamos/{Id(prestamo)}{sufijo}";

    private static object Prorroga(JsonElement prestamo, Guid? clave = null, string? nuevaFecha = null) => new
    {
        idempotencyKey = clave ?? Guid.NewGuid(),
        version = prestamo.GetProperty("version").GetString(),
        fechaPago = Hoy.ToString("yyyy-MM-dd"),
        medio = "Yape",
        nota = (string?)null,
        nuevaFechaVencimiento = nuevaFecha,
    };

    [Fact]
    public async Task Prorrogar_cobra_el_interes_y_crea_una_cuota_nueva_con_el_saldo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(FechaLibre(1000m, entregaHaceDias: 10, venceEnDias: 5));
        prestamo.GetProperty("acciones").GetProperty("puedeProrrogar").GetBoolean().Should().BeTrue();

        var previa = (await s.Post(Ruta(prestamo, "/prorroga/vista-previa"), new { })).Ok();
        previa["monto"].GetDecimal().Should().Be(150m);
        previa["fechaEditable"].GetBoolean().Should().BeTrue();
        previa["cuotaActual"].GetProperty("numero").GetInt32().Should().Be(1);
        previa["nuevaCuota"].GetProperty("numero").GetInt32().Should().Be(2);
        previa["nuevaCuota"].GetProperty("monto").GetDecimal().Should().Be(1150m);
        previa["nuevaCuota"].GetProperty("montoInteres").GetDecimal().Should().Be(150m);
        previa["nuevaCuota"].GetProperty("montoCapital").GetDecimal().Should().Be(1000m);
        var fechaNueva = previa["nuevaCuota"].GetProperty("fechaVencimiento").GetString()!;

        var r = (await s.Post(Ruta(prestamo, "/prorroga"), Prorroga(prestamo))).Ok(HttpStatusCode.Created);

        r["pago"].GetProperty("tipo").GetString().Should().Be("SoloInteres");
        r["pago"].GetProperty("monto").GetDecimal().Should().Be(150m);
        var detalle = r["prestamo"];
        detalle.GetProperty("estado").GetString().Should().Be("Prorrogado");
        detalle.GetProperty("numeroProrrogas").GetInt32().Should().Be(1);
        detalle.GetProperty("cuotas").EnumerateArray().Select(c => c.GetProperty("estado").GetString()).Should().Equal("Prorrogada", "Pendiente");
        detalle.GetProperty("cuotas")[0].GetProperty("saldo").GetDecimal().Should().Be(0);
        detalle.GetProperty("cuotas")[1].GetProperty("fechaVencimiento").GetString().Should().Be(fechaNueva);
        detalle.GetProperty("saldoPendiente").GetDecimal().Should().Be(1150m);
        detalle.GetProperty("totalPagado").GetDecimal().Should().Be(150m);

        var anulada = (await s.Post(Ruta(prestamo, $"/pagos/{r["pago"].GetProperty("id").GetGuid()}/anular"),
            new { motivo = "Prórroga por error", version = detalle.GetProperty("version").GetString() })).Ok();
        anulada["estado"].GetString().Should().Be("Activo");
        anulada["cuotas"].EnumerateArray().Select(c => c.GetProperty("estado").GetString()).Should().Equal("Pendiente", "Anulada");
        anulada["saldoPendiente"].GetDecimal().Should().Be(1150m);
    }

    [Fact]
    public async Task La_prorroga_permite_elegir_fecha_en_fecha_libre_y_es_idempotente()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var prestamo = await s.PrestamoAsync(FechaLibre(500m, entregaHaceDias: 10, venceEnDias: 5));
        var elegida = Hoy.AddDays(45).ToString("yyyy-MM-dd");
        var clave = Guid.NewGuid();

        (await s.Post(Ruta(prestamo, "/prorroga"), Prorroga(prestamo, nuevaFecha: Hoy.AddDays(2).ToString("yyyy-MM-dd"))))
            .Estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        var previa = (await s.Post(Ruta(prestamo, "/prorroga/vista-previa"), new { nuevaFechaVencimiento = elegida })).Ok();
        previa["nuevaCuota"].GetProperty("fechaVencimiento").GetString().Should().Be(elegida);

        var primero = (await s.Post(Ruta(prestamo, "/prorroga"), Prorroga(prestamo, clave, elegida))).Ok(HttpStatusCode.Created);
        var reintento = (await s.Post(Ruta(prestamo, "/prorroga"), Prorroga(prestamo, clave, elegida))).Ok(HttpStatusCode.OK);

        reintento["pago"].GetProperty("id").GetGuid().Should().Be(primero["pago"].GetProperty("id").GetGuid());
        primero["prestamo"].GetProperty("cuotas")[1].GetProperty("fechaVencimiento").GetString().Should().Be(elegida);
        (await s.DetalleAsync(Id(prestamo))).GetProperty("cuotas").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Prorrogar_un_prestamo_sin_interes_registra_un_pago_de_cero_y_solo_funciona_en_modalidades_permitidas()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var libre = await s.PrestamoAsync(FechaLibre(400m, tasa: null, venceEnDias: 3));
        var r = (await s.Post(Ruta(libre, "/prorroga"), Prorroga(libre))).Ok(HttpStatusCode.Created);
        r["pago"].GetProperty("monto").GetDecimal().Should().Be(0m);
        r["pago"].GetProperty("medio").GetString().Should().Be("Otro");

        var diario = await s.PrestamoAsync(Diario(100m, 5));
        (await s.Post(Ruta(diario, "/prorroga/vista-previa"), new { })).Falla(HttpStatusCode.UnprocessableEntity, "prorroga_no_disponible");
        (await s.Post(Ruta(diario, "/prorroga"), Prorroga(diario))).Falla(HttpStatusCode.UnprocessableEntity, "prorroga_no_disponible");
    }

    [Fact]
    public async Task Renovar_liquida_el_saldo_con_el_nuevo_prestamo_y_se_puede_revertir_anulando_el_nuevo()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var cliente = await s.ClienteAsync();
        var anterior = await s.PrestamoAsync(cliente, Diario(1000m, 10, entregaHaceDias: 5, tasa: null));
        var tras = (await s.PagarAsync(anterior, 300m)).Ok(HttpStatusCode.Created)["prestamo"];
        var nuevo = Diario(1500m, 6, tasa: null);

        var previa = (await s.Post(Ruta(anterior, "/renovacion/vista-previa"), new { nuevo })).Ok();
        previa["saldoADescontar"].GetDecimal().Should().Be(700m);
        previa["efectivoEntregado"].GetDecimal().Should().Be(800m);
        previa["cronograma"].GetProperty("total").GetDecimal().Should().Be(1500m);

        var tropoPoco = (await s.Post(Ruta(anterior, "/renovacion/vista-previa"), new { nuevo = Diario(500m, 6, tasa: null) }))
            .Falla(HttpStatusCode.UnprocessableEntity, "renovacion_efectivo_insuficiente");
        tropoPoco["saldoADescontar"].GetDecimal().Should().Be(700m);

        var clave = Guid.NewGuid();
        var cuerpo = new { idempotencyKey = clave, version = tras.GetProperty("version").GetString(), nuevo };
        var r = (await s.Post(Ruta(anterior, "/renovacion"), cuerpo)).Ok(HttpStatusCode.Created);

        var viejo = r["prestamoAnterior"];
        var recien = r["prestamoNuevo"];
        viejo.GetProperty("estado").GetString().Should().Be("Renovado");
        viejo.GetProperty("saldoPendiente").GetDecimal().Should().Be(0);
        viejo.GetProperty("prestamoRenovacionId").GetGuid().Should().Be(Id(recien));
        viejo.GetProperty("totalPagado").GetDecimal().Should().Be(1000m);
        viejo.GetProperty("pagos")[0].GetProperty("tipo").GetString().Should().Be("LiquidacionRenovacion");
        recien.GetProperty("prestamoOrigenId").GetGuid().Should().Be(Id(anterior));
        recien.GetProperty("estado").GetString().Should().Be("Activo");
        recien.GetProperty("codigo").GetString().Should().Be("P-000002");
        recien.GetProperty("efectivoEntregado").GetDecimal().Should().Be(800m);
        recien.GetProperty("cliente").GetProperty("id").GetGuid().Should().Be(cliente);

        var reintento = (await s.Post(Ruta(anterior, "/renovacion"), cuerpo)).Ok(HttpStatusCode.OK);
        Id(reintento["prestamoNuevo"]).Should().Be(Id(recien));
        (await s.Get("/api/v1/prestamos")).Ok()["total"].GetInt32().Should().Be(2);

        var anulado = (await s.Post(Ruta(recien, "/anular"), new { motivo = "Renovación por error", version = recien.GetProperty("version").GetString() })).Ok();
        anulado["estado"].GetString().Should().Be("Anulado");
        var reactivado = await s.DetalleAsync(Id(anterior));
        reactivado.GetProperty("estado").GetString().Should().Be("Activo");
        reactivado.GetProperty("saldoPendiente").GetDecimal().Should().Be(700m);
        reactivado.GetProperty("prestamoRenovacionId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task No_se_puede_renovar_con_version_vieja_ni_un_prestamo_ya_cerrado()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var anterior = await s.PrestamoAsync(Diario(100m, 4, tasa: null));
        var nuevo = Diario(200m, 4, tasa: null);

        (await s.Post(Ruta(anterior, "/renovacion"), new { idempotencyKey = Guid.NewGuid(), version = "AAAAAAAAB9E=", nuevo }))
            .Falla(HttpStatusCode.Conflict, "concurrencia");

        var pagado = (await s.PagarAsync(anterior, 100m)).Ok(HttpStatusCode.Created)["prestamo"];
        (await s.Post(Ruta(anterior, "/renovacion"), new { idempotencyKey = Guid.NewGuid(), version = pagado.GetProperty("version").GetString(), nuevo }))
            .Estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await s.Post(Ruta(anterior, "/renovacion/vista-previa"), new { nuevo })).Estado.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
