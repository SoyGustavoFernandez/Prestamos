using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;
using static Prestamos.Domain.Tests.Fabrica;

namespace Prestamos.Domain.Tests;

/// <summary>Casos 1 a 14 de la sección 7 de la especificación, con sus cifras exactas.</summary>
public class CasosReferenciaTests
{
    [Theory]
    [InlineData(0.01, 38.34, 38.14)] // Caso 1
    [InlineData(1.00, 39, 19)] // Caso 2
    public void Casos_1_y_2_diario_30_cuotas(double paso, double cuota, double ultima)
    {
        var c = Cronograma.Generar(Condiciones(paso: (decimal)paso));

        c.Total.Should().Be(1150m);
        c.Cuotas.Should().HaveCount(30);
        c.Cuotas.Take(29).Should().OnlyContain(x => x.Monto == (decimal)cuota);
        c.Cuotas[^1].Monto.Should().Be((decimal)ultima);
        c.Cuotas.Sum(x => x.Monto).Should().Be(1150m);
        c.Cuotas.Sum(x => x.Capital).Should().Be(1000m);
        c.Cuotas.Should().OnlyContain(x => x.Capital >= 0 && x.Interes >= 0 && x.Capital + x.Interes == x.Monto);
        c.FechaPrimera.Should().Be(Hoy.AddDays(1));
        c.FechaUltima.Should().Be(Hoy.AddDays(30));
    }

    [Fact]
    public void Caso_3_mensual_a_fin_de_mes_desde_setiembre()
    {
        var c = Cronograma.Generar(Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.FinDeMes, cuotas: 10,
            entrega: F(2026, 8, 31), primera: F(2026, 9, 30)));

        c.Cuotas.Select(x => x.Fecha).Should().Equal(
            F(2026, 9, 30), F(2026, 10, 31), F(2026, 11, 30), F(2026, 12, 31), F(2027, 1, 31),
            F(2027, 2, 28), F(2027, 3, 31), F(2027, 4, 30), F(2027, 5, 31), F(2027, 6, 30));

        var bisiesto = Cronograma.Generar(Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.FinDeMes,
            cuotas: 3, entrega: F(2027, 12, 1), primera: F(2027, 12, 31)));
        bisiesto.Cuotas[2].Fecha.Should().Be(F(2028, 2, 29));
    }

    [Fact]
    public void Caso_4_mensual_dia_15_con_31_cuotas()
    {
        var c = Cronograma.Generar(Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.DiaFijo, dia: 15,
            cuotas: 31, entrega: F(2026, 12, 15)));

        c.Cuotas.Should().HaveCount(31);
        c.Cuotas.Should().OnlyContain(x => x.Fecha.Day == 15);
        c.FechaPrimera.Should().Be(F(2027, 1, 15));
        c.FechaUltima.Should().Be(F(2029, 7, 15));
    }

    [Fact]
    public void Caso_5_mensual_dia_31_se_ajusta_en_meses_cortos()
    {
        var c = Cronograma.Generar(Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.DiaFijo, dia: 31,
            cuotas: 6, entrega: F(2026, 12, 20), primera: F(2027, 1, 31)));

        c.Cuotas.Select(x => x.Fecha).Should().Equal(
            F(2027, 1, 31), F(2027, 2, 28), F(2027, 3, 31), F(2027, 4, 30), F(2027, 5, 31), F(2027, 6, 30));
    }

    [Fact]
    public void Caso_6_monto_manual_sin_tasa()
    {
        var c = Cronograma.Generar(Condiciones(5000m, TipoInteres.Manual, total: 6249.12m, modalidad: Modalidad.Mensual,
            regla: ReglaMensual.DiaFijo, dia: 5, cuotas: 12, cuotaManual: 520.76m));

        c.Cuotas.Should().HaveCount(12).And.OnlyContain(x => x.Monto == 520.76m);
        c.Total.Should().Be(6249.12m);
        c.InteresTotal.Should().Be(1249.12m);
        c.Cuotas.Sum(x => x.Capital).Should().Be(5000m);
    }

    [Fact]
    public void Caso_7_pago_parcial_en_dos_partes()
    {
        var p = Prestamo(Condiciones(1000m, TipoInteres.Manual, total: 1098m, modalidad: Modalidad.Semanal, cuotas: 2));

        p.Pagar(500m);
        var cuota = p.Ordenadas()[0];
        cuota.Monto.Should().Be(549m);
        cuota.Estado.Should().Be(EstadoCuota.Parcial);
        cuota.Saldo.Should().Be(49m);
        cuota.PagadoInteres.Should().Be(cuota.MontoInteres, "primero se cubre el interés");

        p.Pagar(49m);
        cuota.Estado.Should().Be(EstadoCuota.Pagada);
        cuota.Saldo.Should().Be(0);
        cuota.FechaPagoCompleto.Should().Be(Hoy);
        p.SaldoPendiente.Should().Be(549m);
    }

    [Fact]
    public void Caso_8_pago_adelantado()
    {
        var p = Prestamo(Condiciones(modalidad: Modalidad.Semanal, cuotas: 4, primera: Hoy.AddDays(3)));
        var cuota = p.Ordenadas()[0];

        p.Pagar(cuota.Monto);

        cuota.Estado.Should().Be(EstadoCuota.Pagada);
        cuota.FechaPagoCompleto.Should().Be(cuota.FechaVencimiento.AddDays(-3));
        cuota.EstaVencida(cuota.FechaVencimiento.AddDays(1)).Should().BeFalse();
    }

    [Fact]
    public void Caso_9_el_excedente_cubre_las_tres_cuotas_mas_antiguas()
    {
        var p = Prestamo();

        var pago = p.Pagar(38.34m * 3);

        p.Ordenadas().Take(3).Should().OnlyContain(c => c.Estado == EstadoCuota.Pagada);
        p.Ordenadas().Skip(3).Should().OnlyContain(c => c.Estado == EstadoCuota.Pendiente);
        pago.Aplicaciones.Should().HaveCount(3);
        p.CuotaMasAntigua!.Numero.Should().Be(4);
    }

    [Fact]
    public void Caso_10_fecha_libre_sin_interes_con_prorroga()
    {
        var p = Libre(600m, 0m, vence: Hoy.AddDays(10));

        var pago = p.Prorrogar(Hoy, MedioPago.Efectivo, null, null, 1, Hoy, Ahora);

        pago.Monto.Should().Be(0m);
        pago.Medio.Should().Be(MedioPago.Otro);
        pago.Tipo.Should().Be(TipoPago.SoloInteres);
        var cuotas = p.Ordenadas();
        cuotas[0].Estado.Should().Be(EstadoCuota.Prorrogada);
        cuotas[0].Saldo.Should().Be(0);
        cuotas[1].Numero.Should().Be(2);
        cuotas[1].Monto.Should().Be(600m);
        cuotas[1].FechaVencimiento.Should().Be(Hoy.AddDays(10).AddMonths(1));
        p.Estado.Should().Be(EstadoPrestamo.Prorrogado);
        p.SaldoPendiente.Should().Be(600m);
        p.NumeroProrrogas.Should().Be(1);
    }

    [Fact]
    public void Caso_11_prorroga_y_cancelacion_cobran_300_de_interes()
    {
        var p = Libre();
        p.SaldoPendiente.Should().Be(1150m);

        var interes = p.Prorrogar(Hoy, MedioPago.Yape, null, null, 1, Hoy, Ahora);

        interes.Monto.Should().Be(150m);
        p.SaldoPendiente.Should().Be(1150m);
        p.Estado.Should().Be(EstadoPrestamo.Prorrogado);

        p.Pagar(1150m);

        p.Estado.Should().Be(EstadoPrestamo.Cancelado);
        p.SaldoPendiente.Should().Be(0);
        p.InteresCobrado.Should().Be(300m);
        p.TotalPagado.Should().Be(1300m);
    }

    [Fact]
    public void Caso_12_renovacion_descuenta_el_saldo()
    {
        var anterior = Prestamo(Condiciones(1000m, TipoInteres.SinInteres, cuotas: 10));
        anterior.Pagar(400m);

        anterior.CalcularRenovacion(1000m).Should().Be((600m, 400m));
        var nuevo = anterior.Renovar("P-000002", Condiciones(), null, Ahora);

        nuevo.EfectivoEntregado.Should().Be(400m);
        nuevo.PrestamoOrigenId.Should().Be(anterior.Id);
        anterior.Estado.Should().Be(EstadoPrestamo.Renovado);
        anterior.PrestamoRenovacionId.Should().Be(nuevo.Id);
        anterior.SaldoPendiente.Should().Be(0);
        anterior.Cuotas.Should().OnlyContain(c => c.Estado == EstadoCuota.Pagada);
        var liquidacion = anterior.Pagos.Single(x => x.Tipo == TipoPago.LiquidacionRenovacion);
        liquidacion.Monto.Should().Be(600m);
        liquidacion.Medio.Should().Be(MedioPago.LiquidacionRenovacion);
    }

    [Fact]
    public void Caso_13_renovacion_sin_efectivo_se_bloquea()
    {
        var anterior = Prestamo(Condiciones(1200m, TipoInteres.SinInteres, cuotas: 12));

        var accion = () => anterior.Renovar("P-000002", Condiciones(), null, Ahora);

        var error = accion.Should().Throw<DomainException>().Which;
        error.Codigo.Should().Be("renovacion_efectivo_insuficiente");
        error.Datos["saldoADescontar"].Should().Be(1200m);
        anterior.Estado.Should().Be(EstadoPrestamo.Activo);
        anterior.Pagos.Should().BeEmpty();
    }

    [Fact]
    public void Caso_14_redondeo_invalido_con_sugerencia()
    {
        var accion = () => Cronograma.Generar(Condiciones(100m, TipoInteres.SinInteres, paso: 1.00m));

        var error = accion.Should().Throw<DomainException>().Which;
        error.Codigo.Should().Be("redondeo_invalido");
        error.Datos["sugerencia"].Should().BeOfType<string>().Which.Should().NotBeEmpty();
    }
}
