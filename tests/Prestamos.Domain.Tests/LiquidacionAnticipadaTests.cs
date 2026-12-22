using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;
using static Prestamos.Domain.Tests.Fabrica;

namespace Prestamos.Domain.Tests;

/// <summary>RN-15: pago total anticipado y prórroga mensual de la última cuota.</summary>
public class LiquidacionAnticipadaTests
{
    // Entrega 31/12/2025; cuotas a fin de mes: 31/01, 28/02 y 31/03 de 2026.
    private static Prestamo Crear(decimal capital = 100m, int cuotas = 3, decimal paso = 0.01m) =>
        Fabrica.Prestamo(Condiciones(capital, tasa: 0.20m, modalidad: Modalidad.Mensual, cuotas: cuotas,
            regla: ReglaMensual.FinDeMes, entrega: F(2025, 12, 31), paso: paso)
            with { FormaPagoCapital = FormaPagoCapital.AlFinal });

    private static Pago Liquidar(Prestamo p, DateOnly fecha, CalculoInteres calculo = CalculoInteres.MesCompleto) =>
        p.Liquidar(fecha, MedioPago.Efectivo, null, calculo, fecha, Ahora);

    private static object[] Foto(Prestamo p) =>
        [.. p.Ordenadas().Select(c => (object)(c.Estado, c.PagadoInteres, c.PagadoCapital, c.InteresCondonado, c.FechaPagoCompleto))];

    [Fact]
    public void En_el_segundo_mes_completo_cobra_lo_vencido_el_mes_y_el_capital_y_perdona_marzo()
    {
        var p = Crear();

        var vista = p.VistaPreviaLiquidacion(F(2026, 2, 28), CalculoInteres.MesCompleto, F(2026, 2, 28));

        vista.SaldoVencido.Should().Be(20m);
        vista.InteresMes.Should().Be(20m);
        vista.Capital.Should().Be(100m);
        vista.Monto.Should().Be(140m);
        vista.InteresPerdonado.Should().Be(20m);

        var pago = Liquidar(p, F(2026, 2, 28));

        pago.Tipo.Should().Be(TipoPago.LiquidacionAnticipada);
        pago.Monto.Should().Be(140m);
        pago.InteresCondonado.Should().Be(20m);
        p.Estado.Should().Be(EstadoPrestamo.Cancelado);
        p.SaldoPendiente.Should().Be(0m);
        p.InteresCondonado.Should().Be(20m);
        p.InteresCobrado.Should().Be(40m);
        p.Ordenadas().Should().OnlyContain(c => c.Estado == EstadoCuota.Pagada);
    }

    [Fact]
    public void A_mitad_de_mes_por_dias_cobra_la_mitad_del_interes()
    {
        var p = Crear();
        p.Pagar(20m, F(2026, 1, 31));

        // Período 31/01 → 28/02: 28 días; al 14/02 van 14.
        var vista = p.VistaPreviaLiquidacion(F(2026, 2, 14), CalculoInteres.PorDias, F(2026, 2, 14));

        vista.DiasPeriodo.Should().Be(28);
        vista.DiasTranscurridos.Should().Be(14);
        vista.PeriodoDesde.Should().Be(F(2026, 1, 31));
        vista.PeriodoHasta.Should().Be(F(2026, 2, 28));
        vista.InteresMes.Should().Be(10m);
        vista.Monto.Should().Be(110m);
        vista.InteresPerdonado.Should().Be(30m);
        p.VistaPreviaLiquidacion(F(2026, 2, 14), CalculoInteres.MesCompleto, F(2026, 2, 14)).Monto.Should().Be(120m);
    }

    [Fact]
    public void El_primer_periodo_empieza_en_la_entrega_y_redondea_hacia_arriba_al_paso()
    {
        var p = Crear(paso: 0.10m);

        // 20 × 10 / 31 = 6.4516 → 6.50
        var vista = p.VistaPreviaLiquidacion(F(2026, 1, 10), CalculoInteres.PorDias, F(2026, 1, 10));

        vista.InteresMes.Should().Be(6.50m);
        vista.Monto.Should().Be(106.50m);
    }

    [Theory]
    [InlineData(CalculoInteres.PorDias, 0, 100)]
    [InlineData(CalculoInteres.MesCompleto, 5, 105)]
    public void Descuenta_lo_ya_pagado_del_mes_sin_saldo_negativo(CalculoInteres calculo, decimal interesMes, decimal monto)
    {
        var p = Crear();
        p.Pagar(35m, F(2026, 1, 31)); // enero completo y 15 de febrero

        var vista = p.VistaPreviaLiquidacion(F(2026, 2, 14), calculo, F(2026, 2, 14));

        vista.InteresMes.Should().Be(interesMes);
        vista.Monto.Should().Be(monto);
    }

    [Fact]
    public void El_interes_adelantado_de_meses_posteriores_se_descuenta_del_total()
    {
        var p = Crear();
        p.Pagar(60m, F(2026, 1, 31)); // pagó por adelantado los tres meses de interés

        var vista = p.VistaPreviaLiquidacion(F(2026, 1, 31), CalculoInteres.MesCompleto, F(2026, 1, 31));

        vista.InteresAdelantado.Should().Be(40m);
        vista.Monto.Should().Be(60m);
        vista.InteresPerdonado.Should().Be(40m);

        Liquidar(p, F(2026, 1, 31));

        p.TotalPagado.Should().Be(120m); // capital + solo el interés de enero
        p.InteresCobrado.Should().Be(20m);
        p.Estado.Should().Be(EstadoPrestamo.Cancelado);
    }

    [Fact]
    public void El_descuento_por_adelantos_nunca_deja_un_cobro_negativo()
    {
        var p = Crear(cuotas: 10);
        p.Pagar(150m, F(2026, 1, 31));

        var pago = Liquidar(p, F(2026, 1, 31));

        pago.Monto.Should().Be(0m);
        p.SaldoPendiente.Should().Be(0m);
    }

    [Fact]
    public void Anular_la_liquidacion_restaura_exactamente_las_cuotas()
    {
        var p = Crear();
        p.Pagar(45m, F(2026, 1, 31)); // cuota 1 pagada, cuota 2 pagada en interés, 5 de la 3
        var antes = Foto(p);
        var pago = Liquidar(p, F(2026, 1, 31));

        p.AnularPago(pago.Id, "Error de registro", null, Ahora);

        Foto(p).Should().Equal(antes);
        p.Estado.Should().Be(EstadoPrestamo.Activo);
        p.InteresCondonado.Should().Be(0m);
    }

    [Fact]
    public void Con_una_liquidacion_no_se_anulan_los_pagos_anteriores()
    {
        var p = Crear();
        var primero = p.Pagar(20m, F(2026, 1, 31));
        Liquidar(p, F(2026, 2, 28));

        p.MotivoNoAnulable(primero)!.Codigo.Should().Be("pago_no_anulable");
    }

    [Fact]
    public void Solo_se_liquida_un_prestamo_vigente_con_capital_al_final()
    {
        var repartido = Fabrica.Prestamo();
        repartido.PuedeLiquidar.Should().BeFalse();
        FluentActions.Invoking(() => Liquidar(repartido, Hoy)).Should().Throw<DomainException>()
            .Which.Codigo.Should().Be("liquidacion_no_disponible");

        var p = Crear();
        p.PuedeLiquidar.Should().BeTrue();
        Liquidar(p, F(2026, 1, 31));
        p.PuedeLiquidar.Should().BeFalse();
    }

    [Fact]
    public void No_admite_una_fecha_futura_ni_anterior_a_la_entrega()
    {
        var p = Crear();

        FluentActions.Invoking(() => p.VistaPreviaLiquidacion(F(2026, 2, 1), CalculoInteres.MesCompleto, F(2026, 1, 31)))
            .Should().Throw<DomainException>();
        FluentActions.Invoking(() => Liquidar(p, F(2025, 12, 30))).Should().Throw<DomainException>();
    }

    // ---------- Prórroga de la última cuota ----------

    private static Pago Prorrogar(Prestamo p, DateOnly fecha) =>
        p.Prorrogar(fecha, MedioPago.Efectivo, null, null, 1, fecha, Ahora);

    [Fact]
    public void Solo_prorroga_cuando_queda_la_ultima_cuota_sin_capital_pagado()
    {
        var p = Crear();
        p.PuedeProrrogar.Should().BeFalse();
        p.Pagar(20m, F(2026, 1, 31));
        p.PuedeProrrogar.Should().BeFalse();
        p.Pagar(20m, F(2026, 2, 28));
        p.PuedeProrrogar.Should().BeTrue();
        p.Pagar(30m, F(2026, 3, 1)); // interés de marzo y 10 de capital
        p.PuedeProrrogar.Should().BeFalse();
    }

    [Fact]
    public void Corre_el_capital_un_mes_todas_las_veces_que_haga_falta_y_se_puede_anular()
    {
        var p = Crear();
        p.Pagar(40m, F(2026, 2, 28));

        Prorrogar(p, F(2026, 3, 31)).Monto.Should().Be(20m);
        var segunda = Prorrogar(p, F(2026, 4, 30));

        p.Estado.Should().Be(EstadoPrestamo.Prorrogado);
        p.NumeroProrrogas.Should().Be(2);
        p.CuotaMasAntigua!.Numero.Should().Be(5);
        p.CuotaMasAntigua.Monto.Should().Be(120m);
        p.CuotaMasAntigua.FechaVencimiento.Should().Be(F(2026, 5, 31));
        p.SaldoPendiente.Should().Be(120m);

        p.AnularPago(segunda.Id, "Error de registro", null, Ahora);

        p.NumeroProrrogas.Should().Be(1);
        p.CuotaMasAntigua!.Numero.Should().Be(4);
        p.PuedeProrrogar.Should().BeTrue();
    }

    [Fact]
    public void Tras_prorrogar_se_puede_liquidar_por_dias()
    {
        var p = Crear();
        p.Pagar(40m, F(2026, 2, 28));
        Prorrogar(p, F(2026, 3, 31));

        // Período 31/03 → 30/04: 30 días; al 15/04 van 15.
        var vista = p.VistaPreviaLiquidacion(F(2026, 4, 15), CalculoInteres.PorDias, F(2026, 4, 15));

        vista.Monto.Should().Be(110m);
        Liquidar(p, F(2026, 4, 15), CalculoInteres.PorDias);
        p.Estado.Should().Be(EstadoPrestamo.Cancelado);
    }

    [Fact]
    public void Si_el_mes_en_curso_ya_se_pago_con_la_prorroga_solo_cobra_el_capital()
    {
        var p = Crear();
        p.Pagar(40m, F(2026, 2, 28));
        Prorrogar(p, F(2026, 3, 10)); // paga marzo antes de que venza

        var vista = p.VistaPreviaLiquidacion(F(2026, 3, 10), CalculoInteres.MesCompleto, F(2026, 3, 10));

        vista.InteresMes.Should().Be(0m);
        vista.Monto.Should().Be(100m);
        vista.InteresPerdonado.Should().Be(20m);
    }
}
