using System.Net;
using System.Text.Json;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

/// <summary>RN-15: préstamo de solo interés mensual con el capital en la última cuota.</summary>
[Collection("api")]
public class CapitalAlFinalTests(ApiFixture fixture)
{
    private static string Ruta(JsonElement prestamo, string sufijo = "") =>
        $"/api/v1/prestamos/{prestamo.GetProperty("id").GetGuid()}{sufijo}";

    private static object Mensual(
        decimal capital = 100m, int cuotas = 3, string? forma = "AlFinal", string tipo = "Tasa", decimal? tasa = 0.20m,
        string modalidad = "Mensual") => new
        {
            capital,
            tipoInteres = tipo,
            tasaInteres = tipo == "Tasa" ? tasa : null,
            totalManual = tipo == "Manual" ? capital + 60m : (decimal?)null,
            modalidad,
            reglaMensual = modalidad == "Mensual" ? "DiaFijo" : null,
            diaPagoMensual = modalidad == "Mensual" ? 15 : (int?)null,
            numeroCuotas = cuotas,
            formaPagoCapital = forma,
            fechaEntrega = Hoy.ToString("yyyy-MM-dd"),
        };

    private static decimal[] Valores(JsonElement prestamo, string campo) =>
        [.. prestamo.GetProperty("cuotas").EnumerateArray().Select(c => c.GetProperty(campo).GetDecimal())];

    [Fact]
    public async Task Vista_previa_y_prestamo_guardado_con_solo_interes()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var previa = (await s.Post("/api/v1/prestamos/vista-previa", Mensual())).Ok();
        var p = await s.PrestamoAsync(Mensual());

        previa["total"].GetDecimal().Should().Be(160m);
        previa["interesTotal"].GetDecimal().Should().Be(60m);
        previa["montoCuota"].GetDecimal().Should().Be(20m);
        previa["montoUltimaCuota"].GetDecimal().Should().Be(120m);
        previa["esPagoUnico"].GetBoolean().Should().BeFalse();
        p.GetProperty("formaPagoCapital").GetString().Should().Be("AlFinal");
        p.GetProperty("tasaInteres").GetDecimal().Should().Be(0.20m);
        p.GetProperty("total").GetDecimal().Should().Be(160m);
        p.GetProperty("acciones").GetProperty("puedeProrrogar").GetBoolean().Should().BeFalse();
        Valores(p, "monto").Should().Equal(20m, 20m, 120m);
        Valores(p, "montoCapital").Should().Equal(0m, 0m, 100m);

        // Se lee igual desde la base de datos.
        var leido = await s.DetalleAsync(p.GetProperty("id").GetGuid());
        leido.GetProperty("formaPagoCapital").GetString().Should().Be("AlFinal");
    }

    [Fact]
    public async Task Sin_el_campo_el_capital_va_repartido()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var p = await s.PrestamoAsync(Mensual(forma: null));

        p.GetProperty("formaPagoCapital").GetString().Should().Be("Repartido");
        Valores(p, "monto").Should().Equal(40m, 40m, 40m);
        (await s.PrestamoAsync(Diario(100m, 5))).GetProperty("formaPagoCapital").GetString().Should().Be("Repartido");
    }

    [Theory]
    [InlineData("Diario", "Tasa", 3, "formaPagoCapital")]
    [InlineData("Semanal", "Tasa", 3, "formaPagoCapital")]
    [InlineData("Mensual", "SinInteres", 3, "formaPagoCapital")]
    [InlineData("Mensual", "Manual", 3, "formaPagoCapital")]
    [InlineData("Mensual", "Tasa", 1, "numeroCuotas")]
    public async Task Rechaza_las_combinaciones_no_permitidas(string modalidad, string tipo, int cuotas, string campo)
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);

        var r = (await s.Post("/api/v1/prestamos/vista-previa", Mensual(modalidad: modalidad, tipo: tipo, cuotas: cuotas)))
            .Falla(HttpStatusCode.BadRequest, "validacion");

        r["errors"].TryGetProperty(campo, out var mensajes).Should().BeTrue(r.Json.ToString());
        mensajes[0].GetString().Should().Contain("capital al final");
    }

    [Fact]
    public async Task Pagos_contrato_y_renovacion_siguen_las_reglas_actuales()
    {
        var s = await Sesion.NuevaAsync(fixture.Factory);
        var p = await s.PrestamoAsync(Mensual());

        var tras = (await s.PagarAsync(p, 30m)).Ok(HttpStatusCode.Created)["prestamo"];
        Valores(tras, "saldo").Should().Equal(0m, 10m, 120m);
        tras.GetProperty("capitalPendiente").GetDecimal().Should().Be(100m);

        (await s.Post(Ruta(p, "/contrato/generar"))).Ok()["tienePdfGenerado"].GetBoolean().Should().BeTrue();

        var nuevo = Mensual(200m);
        var previa = (await s.Post(Ruta(p, "/renovacion/vista-previa"), new { nuevo })).Ok();
        previa["saldoADescontar"].GetDecimal().Should().Be(130m);
        previa["efectivoEntregado"].GetDecimal().Should().Be(70m);
        previa["cronograma"].GetProperty("montoUltimaCuota").GetDecimal().Should().Be(240m);

        var version = (await s.DetalleAsync(p.GetProperty("id").GetGuid())).GetProperty("version").GetString();
        var clave = Guid.NewGuid();
        var cuerpo = new { idempotencyKey = clave, version, nuevo };
        var r = (await s.Post(Ruta(p, "/renovacion"), cuerpo)).Ok(HttpStatusCode.Created);
        r["prestamoNuevo"].GetProperty("formaPagoCapital").GetString().Should().Be("AlFinal");
        r["prestamoAnterior"].GetProperty("saldoPendiente").GetDecimal().Should().Be(0m);

        // La misma clave con otra forma de pago es otra operación.
        (await s.Post(Ruta(p, "/renovacion"), new { idempotencyKey = clave, version, nuevo = Mensual(200m, forma: "Repartido") }))
            .Falla(HttpStatusCode.Conflict, "idempotencia_conflicto");
    }
}
