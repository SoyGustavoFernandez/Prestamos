using System.Net;
using System.Text.Json;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

/// <summary>RN-15: pago total anticipado y prórroga mensual.</summary>
[Collection("api")]
public class LiquidacionAnticipadaTests(ApiFixture fixture)
{
    private static string Ruta(JsonElement prestamo, string sufijo = "") =>
        $"/api/v1/prestamos/{prestamo.GetProperty("id").GetGuid()}{sufijo}";

    private static string Fecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd");

    // Entrega hace 45 días: la primera cuota ya venció y la segunda es la del mes en curso.
    private static object AlFinal() => new
    {
        capital = 100m,
        tipoInteres = "Tasa",
        tasaInteres = 0.20m,
        modalidad = "Mensual",
        reglaMensual = "DiaFijo",
        diaPagoMensual = Hoy.AddDays(-45).Day,
        numeroCuotas = 3,
        formaPagoCapital = "AlFinal",
        fechaEntrega = Fecha(Hoy.AddDays(-45)),
    };

    private static object Liquidacion(JsonElement p, Guid clave, string calculo = "MesCompleto") => new
    {
        idempotencyKey = clave,
        version = p.GetProperty("version").GetString(),
        fechaPago = Fecha(Hoy),
        medio = "Yape",
        calculoInteres = calculo,
    };

    [Fact]
    public async Task Vista_previa_liquidacion_reintento_y_anulacion()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var p = await s.PrestamoAsync(AlFinal());
        p.GetProperty("acciones").GetProperty("puedeLiquidar").GetBoolean().Should().BeTrue();

        var previa = (await s.Post(Ruta(p, "/liquidacion/vista-previa"), new { })).Ok();
        previa["saldoVencido"].GetDecimal().Should().Be(20m);
        previa["interesMes"].GetDecimal().Should().Be(20m);
        previa["capital"].GetDecimal().Should().Be(100m);
        previa["monto"].GetDecimal().Should().Be(140m);
        previa["interesPerdonado"].GetDecimal().Should().Be(20m);
        var porDias = (await s.Post(Ruta(p, "/liquidacion/vista-previa"), new { calculoInteres = "PorDias" })).Ok();
        porDias["interesMes"].GetDecimal().Should().BeInRange(0.01m, 19.99m);

        var cuerpo = Liquidacion(p, Guid.NewGuid());
        var r = (await s.Post(Ruta(p, "/liquidacion"), cuerpo)).Ok(HttpStatusCode.Created);
        var pago = r["pago"];
        pago.GetProperty("tipo").GetString().Should().Be("LiquidacionAnticipada");
        pago.GetProperty("monto").GetDecimal().Should().Be(140m);
        pago.GetProperty("interesCondonado").GetDecimal().Should().Be(20m);

        var leido = await s.DetalleAsync(p.GetProperty("id").GetGuid());
        leido.GetProperty("estado").GetString().Should().Be("Cancelado");
        leido.GetProperty("saldoPendiente").GetDecimal().Should().Be(0m);
        leido.GetProperty("interesCondonado").GetDecimal().Should().Be(20m);

        var reintento = (await s.Post(Ruta(p, "/liquidacion"), cuerpo)).Ok(HttpStatusCode.OK);
        reintento["pago"].GetProperty("id").GetGuid().Should().Be(pago.GetProperty("id").GetGuid());
        (await s.Get("/api/v1/tablero")).Ok()["totales"].GetProperty("cobradoHoy").GetDecimal().Should().Be(140m);

        var anulado = (await s.Post(Ruta(p, $"/pagos/{pago.GetProperty("id").GetGuid()}/anular"),
            new { motivo = "Error de registro", version = leido.GetProperty("version").GetString() })).Ok();
        anulado["estado"].GetString().Should().Be("Activo");
        anulado["saldoPendiente"].GetDecimal().Should().Be(160m);
        anulado["interesCondonado"].GetDecimal().Should().Be(0m);
        (await s.Get("/api/v1/prestamos")).Ok()["items"][0].GetProperty("saldoPendiente").GetDecimal().Should().Be(160m);
    }

    [Fact]
    public async Task Exige_version_actual_y_capital_al_final()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var p = await s.PrestamoAsync(AlFinal());
        await s.PagarAsync(p, 5m);

        (await s.Post(Ruta(p, "/liquidacion"), Liquidacion(p, Guid.NewGuid()))).Falla(HttpStatusCode.Conflict, "concurrencia");

        var diario = await s.PrestamoAsync(Diario(100m, 5));
        diario.GetProperty("acciones").GetProperty("puedeLiquidar").GetBoolean().Should().BeFalse();
        (await s.Post(Ruta(diario, "/liquidacion/vista-previa"), new { }))
            .Falla(HttpStatusCode.UnprocessableEntity, "liquidacion_no_disponible");
    }

    [Fact]
    public async Task La_ultima_cuota_se_corre_un_mes_pagando_solo_el_interes()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var p = await s.PrestamoAsync(AlFinal());
        var tras = (await s.PagarAsync(p, 40m)).Ok(HttpStatusCode.Created)["prestamo"];
        tras.GetProperty("acciones").GetProperty("puedeProrrogar").GetBoolean().Should().BeTrue();

        var r = (await s.Post(Ruta(p, "/prorroga"), new
        {
            idempotencyKey = Guid.NewGuid(),
            version = tras.GetProperty("version").GetString(),
            fechaPago = Fecha(Hoy),
            medio = "Efectivo",
        })).Ok(HttpStatusCode.Created);

        r["pago"].GetProperty("monto").GetDecimal().Should().Be(20m);
        var prorrogado = r["prestamo"];
        prorrogado.GetProperty("estado").GetString().Should().Be("Prorrogado");
        prorrogado.GetProperty("saldoPendiente").GetDecimal().Should().Be(120m);
        prorrogado.GetProperty("acciones").GetProperty("puedeProrrogar").GetBoolean().Should().BeTrue();
        prorrogado.GetProperty("acciones").GetProperty("puedeLiquidar").GetBoolean().Should().BeTrue();
    }
}
