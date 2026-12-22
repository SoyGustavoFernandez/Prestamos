using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;
using static Prestamos.Domain.Tests.Fabrica;

namespace Prestamos.Domain.Tests;

/// <summary>RN-15: cada mes solo interés y, en la última cuota, interés más todo el capital.</summary>
public class CapitalAlFinalTests
{
    private static CondicionesPrestamo AlFinal(
        decimal capital = 100m, decimal tasa = 0.20m, int cuotas = 3, decimal paso = 0.01m) =>
        Condiciones(capital, tasa: tasa, modalidad: Modalidad.Mensual, cuotas: cuotas, regla: ReglaMensual.DiaFijo, dia: 20, paso: paso)
            with { FormaPagoCapital = FormaPagoCapital.AlFinal };

    [Fact]
    public void Ejemplo_100_al_20_por_ciento_mensual_a_3_meses()
    {
        var p = Fabrica.Prestamo(AlFinal());

        p.FormaPagoCapital.Should().Be(FormaPagoCapital.AlFinal);
        p.Ordenadas().Select(c => c.Monto).Should().Equal(20m, 20m, 120m);
        p.Ordenadas().Select(c => c.MontoCapital).Should().Equal(0m, 0m, 100m);
        p.Ordenadas().Select(c => c.MontoInteres).Should().Equal(20m, 20m, 20m);
        p.Ordenadas().Select(c => c.FechaVencimiento).Should().Equal(F(2027, 1, 20), F(2027, 2, 20), F(2027, 3, 20));
        p.InteresTotal.Should().Be(60m);
        p.Total.Should().Be(160m);
        p.TasaInteres.Should().Be(0.20m);
    }

    [Theory]
    [InlineData(0.01, 16.67)]
    [InlineData(0.10, 16.70)]
    [InlineData(0.50, 17.00)]
    [InlineData(1.00, 17.00)]
    public void El_interes_mensual_se_redondea_hacia_arriba_al_paso(decimal paso, decimal interes)
    {
        // 111.11 × 15 % = 16.6665
        var c = Cronograma.Generar(AlFinal(111.11m, 0.15m, 4, paso));

        c.Cuotas.Should().OnlyContain(q => q.Interes == interes);
        c.MontoCuota.Should().Be(interes);
        c.MontoUltimaCuota.Should().Be(111.11m + interes);
        c.InteresTotal.Should().Be(interes * 4);
        c.Total.Should().Be(111.11m + (interes * 4));
    }

    [Fact]
    public void Por_defecto_el_capital_va_repartido_en_las_cuotas()
    {
        var c = Condiciones(100m, tasa: 0.20m, modalidad: Modalidad.Mensual, cuotas: 3, regla: ReglaMensual.DiaFijo, dia: 20);
        var p = Fabrica.Prestamo(c);

        p.FormaPagoCapital.Should().Be(FormaPagoCapital.Repartido);
        p.Total.Should().Be(120m);
        p.Ordenadas().Select(q => q.Monto).Should().Equal(40m, 40m, 40m);
    }

    [Theory]
    [InlineData(Modalidad.Diario)]
    [InlineData(Modalidad.Semanal)]
    [InlineData(Modalidad.FechaLibre)]
    public void Solo_se_permite_en_mensual(Modalidad modalidad)
    {
        var c = AlFinal() with
        {
            Modalidad = modalidad,
            NumeroCuotas = modalidad == Modalidad.FechaLibre ? 1 : 3,
            FechaPrimeraCuota = Hoy.AddDays(30),
        };

        FluentActions.Invoking(() => Cronograma.Generar(c)).Should().Throw<DomainException>()
            .Which.Message.Should().Contain("mensual");
    }

    [Theory]
    [InlineData(TipoInteres.SinInteres)]
    [InlineData(TipoInteres.Manual)]
    public void Solo_se_permite_con_tasa(TipoInteres tipo)
    {
        var c = AlFinal() with { TipoInteres = tipo, TasaInteres = null, TotalManual = tipo == TipoInteres.Manual ? 160m : null };

        FluentActions.Invoking(() => Cronograma.Generar(c)).Should().Throw<DomainException>()
            .Which.Message.Should().Contain("tasa");
    }

    [Fact]
    public void Exige_al_menos_2_cuotas()
    {
        FluentActions.Invoking(() => Cronograma.Generar(AlFinal(cuotas: 1))).Should().Throw<DomainException>()
            .Which.Message.Should().Contain("2 cuotas");
    }

    [Fact]
    public void Exige_una_tasa_mayor_que_cero()
    {
        FluentActions.Invoking(() => Cronograma.Generar(AlFinal(tasa: 0m))).Should().Throw<DomainException>();
    }

    [Fact]
    public void Un_pago_cubre_las_cuotas_en_orden_y_cancela_al_completar()
    {
        var p = Fabrica.Prestamo(AlFinal());

        p.Pagar(30m);

        p.Ordenadas().Select(c => c.Saldo).Should().Equal(0m, 10m, 120m);
        p.CapitalPendiente.Should().Be(100m);
        p.InteresCobrado.Should().Be(30m);

        p.Pagar(130m);

        p.Estado.Should().Be(EstadoPrestamo.Cancelado);
        p.InteresCobrado.Should().Be(60m);
    }

    [Fact]
    public void Anular_un_pago_revierte_las_aplicaciones()
    {
        var p = Fabrica.Prestamo(AlFinal());
        var pago = p.Pagar(20m);

        p.AnularPago(pago.Id, "Error de registro", null, Ahora);

        p.SaldoPendiente.Should().Be(160m);
    }

    [Fact]
    public void No_admite_prorroga()
    {
        var p = Fabrica.Prestamo(AlFinal());

        p.EsPagoUnico.Should().BeFalse();
        p.PuedeProrrogar.Should().BeFalse();
    }

    [Fact]
    public void La_renovacion_descuenta_todo_lo_pendiente()
    {
        var p = Fabrica.Prestamo(AlFinal());
        p.Pagar(20m);

        var nuevo = p.Renovar("P-000002", AlFinal(200m), null, Ahora);

        nuevo.EfectivoEntregado.Should().Be(60m); // 200 − (20 + 120)
        nuevo.FormaPagoCapital.Should().Be(FormaPagoCapital.AlFinal);
        p.Estado.Should().Be(EstadoPrestamo.Renovado);
        p.SaldoPendiente.Should().Be(0m);
    }
}
