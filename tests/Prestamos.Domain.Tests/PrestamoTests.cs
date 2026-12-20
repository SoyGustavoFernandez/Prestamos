using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;
using static Prestamos.Domain.Tests.Fabrica;

namespace Prestamos.Domain.Tests;

public class PrestamoTests
{
    private static void Falla(Action accion, string codigo) =>
        accion.Should().Throw<DomainException>().Which.Codigo.Should().Be(codigo);

    private static void Prorrogar(Prestamo p, DateOnly? nueva = null) =>
        p.Prorrogar(Hoy, MedioPago.Efectivo, null, nueva, 1, Hoy, Ahora);

    [Fact]
    public void La_creacion_guarda_las_condiciones()
    {
        var p = Prestamo(Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.DiaFijo, dia: 5, cuotas: 3));

        p.Should().BeEquivalentTo(new
        {
            Codigo = "P-000001",
            Total = 1150m,
            InteresTotal = 150m,
            TasaInteres = (decimal?)0.15m,
            DiaPagoMensual = (int?)5,
            EfectivoEntregado = 1000m,
            Estado = EstadoPrestamo.Activo,
            EsPagoUnico = false,
            TotalCuotas = 3,
            FechaPrimeraCuota = F(2027, 1, 5),
        });
        p.ProximoVencimiento.Should().Be(F(2027, 1, 5));
        p.Eventos.Should().ContainSingle(e => e.Tipo == TipoEvento.Creado);
        p.InteresPendiente.Should().Be(150m);
        p.CapitalPendiente.Should().Be(1000m);
        p.PuedeAnular.Should().BeTrue();
    }

    [Fact]
    public void La_semanal_y_el_redondeo_a_cincuenta_centimos()
    {
        var c = Cronograma.Generar(Condiciones(modalidad: Modalidad.Semanal, cuotas: 4, paso: 0.50m));

        c.MontoCuota.Should().Be(287.50m);
        c.MontoUltimaCuota.Should().Be(287.50m);
        c.Cuotas.Select(x => x.Fecha).Should().Equal(Hoy.AddDays(7), Hoy.AddDays(14), Hoy.AddDays(21), Hoy.AddDays(28));
    }

    [Theory]
    [InlineData(1.00, 1.01, 3)] // última cuota minúscula: se ajusta el reparto sin negativos
    [InlineData(100, 100.01, 7)]
    [InlineData(0.05, 10, 9)]
    public void El_reparto_nunca_deja_partes_negativas(double capital, double total, int n)
    {
        var c = Cronograma.Generar(Condiciones((decimal)capital, TipoInteres.Manual, total: (decimal)total, cuotas: n));

        c.Cuotas.Sum(x => x.Capital).Should().Be((decimal)capital);
        c.Cuotas.Should().OnlyContain(x => x.Capital >= 0 && x.Interes >= 0);
    }

    [Fact]
    public void El_reparto_se_corrige_con_muchas_combinaciones()
    {
        for (var centimos = 101; centimos <= 700; centimos += 7)
        {
            foreach (var n in new[] { 3, 9, 30, 90 })
            {
                var total = centimos / 100m;
                var montoBase = Math.Ceiling(total / n * 100) / 100;
                if (total - (montoBase * (n - 1)) <= 0)
                {
                    continue;
                }

                var c = Cronograma.Generar(Condiciones(total - 0.5m, TipoInteres.Manual, total: total, cuotas: n));
                c.Cuotas.Sum(x => x.Capital).Should().Be(total - 0.5m);
                c.Cuotas.Should().OnlyContain(x => x.Capital >= 0 && x.Interes >= 0);
            }
        }
    }

    public static TheoryData<CondicionesPrestamo> CondicionesNoValidas => new()
    {
        Condiciones(0m),
        Condiciones(cuotas: 0),
        Condiciones(cuotas: 731),
        Condiciones(modalidad: Modalidad.FechaLibre, cuotas: 2, primera: Hoy.AddDays(5)),
        Condiciones(modalidad: Modalidad.FechaLibre, cuotas: 1),
        Condiciones(modalidad: Modalidad.FechaLibre, cuotas: 1, primera: Hoy),
        Condiciones(paso: 0.25m),
        Condiciones(tasa: null),
        Condiciones(tipo: TipoInteres.Manual, total: 999m),
        Condiciones(cuotaManual: 10m),
        Condiciones(modalidad: Modalidad.Mensual),
        Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.DiaFijo),
        Condiciones(primera: Hoy.AddDays(-1)),
        Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.DiaFijo, dia: 1, primera: Hoy),
    };

    [Theory]
    [MemberData(nameof(CondicionesNoValidas))]
    public void Rechaza_condiciones_no_validas(CondicionesPrestamo condiciones) =>
        Falla(() => Cronograma.Generar(condiciones), "condiciones_invalidas");

    [Fact]
    public void El_redondeo_invalido_sugiere_segun_el_caso()
    {
        Falla(() => Cronograma.Generar(Condiciones(100m, TipoInteres.Manual, total: 100m, cuotas: 3, cuotaManual: 60m)),
            "redondeo_invalido");
        Falla(() => Cronograma.Generar(Condiciones(0.10m, TipoInteres.SinInteres, cuotas: 30)), "redondeo_invalido");
    }

    [Fact]
    public void Un_pago_que_excede_o_no_es_valido_se_rechaza()
    {
        var p = Prestamo();

        var accion = () => p.PrevisualizarPago(1150.01m);
        var error = accion.Should().Throw<DomainException>().Which;
        error.Codigo.Should().Be("pago_excede_saldo");
        error.Datos["saldoPendiente"].Should().Be(1150m);
        Falla(() => p.PrevisualizarPago(0), "monto_invalido");
        Falla(() => p.PrevisualizarPago(1.005m), "monto_invalido");
        Falla(() => p.Pagar(10, Hoy.AddDays(-1)), "fecha_pago_invalida");
        Falla(() => p.RegistrarPago(10, Hoy.AddDays(1), MedioPago.Yape, null, Hoy, Ahora), "fecha_pago_invalida");
        Falla(() => p.RegistrarPago(10, Hoy, MedioPago.LiquidacionRenovacion, null, Hoy, Ahora), "medio_invalido");
        p.Pagos.Should().BeEmpty();
    }

    [Fact]
    public void La_vista_previa_no_modifica_nada()
    {
        var p = Prestamo();

        var lineas = p.PrevisualizarPago(50m);

        lineas.Should().HaveCount(2);
        lineas[0].EstadoResultante.Should().Be(EstadoCuota.Pagada);
        lineas[1].EstadoResultante.Should().Be(EstadoCuota.Parcial);
        lineas[1].SaldoDespues.Should().Be(38.34m - 11.66m);
        p.SaldoPendiente.Should().Be(1150m);
        p.Revision.Should().Be(0);
    }

    [Fact]
    public void El_atraso_se_cuenta_desde_la_cuota_vencida_mas_antigua()
    {
        var p = Prestamo(Condiciones(entrega: Hoy.AddDays(-4)));

        p.EstaAtrasado(Hoy).Should().BeTrue();
        p.DiasAtraso(Hoy).Should().Be(3);
        p.MontoVencido(Hoy).Should().Be(38.34m * 3);
        p.EstaAtrasado(Hoy.AddDays(-3)).Should().BeFalse("una cuota que vence hoy no está vencida");
    }

    [Fact]
    public void Anular_un_pago_revierte_las_aplicaciones_sin_borrarlo()
    {
        var p = Prestamo(Condiciones(cuotas: 2));
        var primero = p.Pagar(600m);
        p.Pagar(550m);
        p.Estado.Should().Be(EstadoPrestamo.Cancelado);
        var usuario = Guid.NewGuid();

        p.AnularPago(primero.Id, "  registrado por error ", usuario, Ahora);

        p.Estado.Should().Be(EstadoPrestamo.Activo);
        p.SaldoPendiente.Should().Be(600m);
        primero.Anulado.Should().BeTrue();
        primero.MotivoAnulacion.Should().Be("registrado por error");
        primero.AnuladoPor.Should().Be(usuario);
        p.Ordenadas()[0].Estado.Should().Be(EstadoCuota.Pendiente);
        p.Ordenadas()[1].Estado.Should().Be(EstadoCuota.Parcial);
        p.TotalPagado.Should().Be(550m);
        p.Pagos.Should().HaveCount(2);
        Falla(() => p.AnularPago(primero.Id, "otra vez", null, Ahora), "pago_no_anulable");
        Falla(() => p.AnularPago(Guid.NewGuid(), "no existe", null, Ahora), "pago_no_anulable");
    }

    [Fact]
    public void Anular_exige_motivo()
    {
        var p = Prestamo();
        var pago = p.Pagar(10m);

        Falla(() => p.AnularPago(pago.Id, "no", null, Ahora), "motivo_invalido");
        Falla(() => Prestamo().Anular(" ", Ahora), "motivo_invalido");
    }

    [Fact]
    public void Anular_una_prorroga_la_deshace()
    {
        var p = Libre();
        var antes = p.Pagar(50m);
        Prorrogar(p);
        var prorroga = p.Pagos.Single(x => x.Tipo == TipoPago.SoloInteres);
        prorroga.Monto.Should().Be(100m);

        Falla(() => p.AnularPago(antes.Id, "motivo", null, Ahora), "prorroga_con_pagos_posteriores");
        p.AnularPago(prorroga.Id, "motivo", null, Ahora);

        p.NumeroProrrogas.Should().Be(0);
        p.Estado.Should().Be(EstadoPrestamo.Activo);
        p.Ordenadas()[0].Estado.Should().Be(EstadoCuota.Parcial);
        p.Ordenadas()[1].Estado.Should().Be(EstadoCuota.Anulada);
        p.SaldoPendiente.Should().Be(1100m);
        p.TotalCuotas.Should().Be(1);

        Prorrogar(p);
        p.Ordenadas()[2].Numero.Should().Be(3, "la numeración no reutiliza las anuladas");
    }

    [Fact]
    public void Anular_una_prorroga_sin_interes_restaura_la_cuota()
    {
        var p = Libre(600m, 0m);
        Prorrogar(p);

        p.AnularPago(p.Pagos.Single().Id, "motivo", null, Ahora);

        p.Ordenadas()[0].Estado.Should().Be(EstadoCuota.Pendiente);
        p.SaldoPendiente.Should().Be(600m);
    }

    [Fact]
    public void No_se_anula_una_prorroga_con_pagos_o_prorrogas_posteriores()
    {
        var p = Libre();
        Prorrogar(p);
        var primera = p.Pagos.Single();
        Prorrogar(p);
        Falla(() => p.AnularPago(primera.Id, "motivo", null, Ahora), "prorroga_con_pagos_posteriores");

        var q = Libre();
        Prorrogar(q);
        q.Pagar(10m);
        Falla(() => q.AnularPago(q.Pagos.First().Id, "motivo", null, Ahora), "prorroga_con_pagos_posteriores");
    }

    [Fact]
    public void La_prorroga_solo_existe_en_pago_unico_sin_capital_pagado()
    {
        Falla(() => Prorrogar(Prestamo()), "prorroga_no_disponible");
        Falla(() => Prorrogar(Prestamo(Condiciones(modalidad: Modalidad.Diario, cuotas: 1))), "prorroga_no_disponible");

        var p = Libre();
        p.Pagar(151m);
        p.PuedeProrrogar.Should().BeFalse();
        Falla(() => Prorrogar(p), "prorroga_no_disponible");
    }

    [Fact]
    public void La_prorroga_mensual_corre_un_mes_segun_la_regla()
    {
        var p = Prestamo(Condiciones(modalidad: Modalidad.Mensual, regla: ReglaMensual.FinDeMes, cuotas: 1,
            entrega: F(2026, 12, 1), primera: F(2027, 1, 31)));

        var vista = p.VistaPreviaProrroga(null, 3);

        vista.FechaEditable.Should().BeFalse();
        vista.NuevaFecha.Should().Be(F(2027, 2, 28));
        vista.Monto.Should().Be(150m);
        Falla(() => p.VistaPreviaProrroga(F(2027, 3, 10), 1), "fecha_no_editable");
    }

    [Fact]
    public void La_prorroga_de_fecha_libre_permite_elegir_la_fecha()
    {
        var p = Libre();

        p.VistaPreviaProrroga(null, 2).NuevaFecha.Should().Be(Hoy.AddMonths(3));
        p.VistaPreviaProrroga(Hoy.AddMonths(5), 1).NuevaFecha.Should().Be(Hoy.AddMonths(5));
        Falla(() => p.VistaPreviaProrroga(Hoy.AddMonths(1), 1), "fecha_no_editable");
    }

    [Fact]
    public void Anular_un_prestamo_sin_pagos_anula_sus_cuotas()
    {
        var p = Prestamo();

        p.Anular("error de registro", Ahora);

        p.Estado.Should().Be(EstadoPrestamo.Anulado);
        p.Cuotas.Should().OnlyContain(c => c.Estado == EstadoCuota.Anulada);
        p.SaldoPendiente.Should().Be(0);
        p.TotalCuotas.Should().Be(30);
        Falla(() => p.Anular("otra vez", Ahora), "prestamo_no_vigente");
        Falla(() => p.Pagar(1), "prestamo_no_vigente");
        Falla(p.ExigirNoAnulado, "prestamo_anulado");

        var conPagos = Prestamo();
        conPagos.Pagar(1);
        Falla(() => conPagos.Anular("motivo", Ahora), "prestamo_con_pagos");
    }

    [Fact]
    public void Revertir_una_renovacion_reactiva_el_anterior()
    {
        var anterior = Prestamo();
        anterior.Pagar(100m);
        var nuevo = anterior.Renovar("P-000002", Condiciones(2000m), "nota", Ahora);
        Falla(() => anterior.AnularPago(anterior.Pagos.First().Id, "motivo", null, Ahora), "pago_no_anulable");

        anterior.RevertirRenovacion(nuevo.Id, null, Ahora);

        anterior.Estado.Should().Be(EstadoPrestamo.Activo);
        anterior.PrestamoRenovacionId.Should().BeNull();
        anterior.SaldoPendiente.Should().Be(1050m);
        anterior.CuotasPagadas.Should().Be(2);
    }

    [Fact]
    public void La_renovacion_no_puede_ser_anterior_al_prestamo()
    {
        var p = Prestamo();

        Falla(() => p.Renovar("P-000002", Condiciones(5000m, entrega: Hoy.AddDays(-1)), null, Ahora),
            "condiciones_invalidas");
    }

    [Fact]
    public void Corregir_fecha_conserva_la_original()
    {
        var p = Prestamo(Condiciones(cuotas: 2));
        var cuota = p.Ordenadas()[0];

        var anterior = p.CorregirFecha(cuota.Id, Hoy.AddDays(9), "fecha mal digitada", Ahora);

        anterior.Should().Be(Hoy.AddDays(1));
        cuota.FechaVencimiento.Should().Be(Hoy.AddDays(9));
        cuota.FechaVencimientoOriginal.Should().Be(Hoy.AddDays(1));
        p.CuotaMasAntigua!.Numero.Should().Be(2);
        Falla(() => p.CorregirFecha(cuota.Id, Hoy.AddDays(9), "igual", Ahora), "fecha_invalida");
        Falla(() => p.CorregirFecha(cuota.Id, Hoy.AddDays(-1), "antes", Ahora), "fecha_invalida");
        Falla(() => p.CorregirFecha(Guid.NewGuid(), Hoy.AddDays(3), "otra", Ahora), "cuota_no_corregible");
    }

    [Fact]
    public void El_contrato_y_el_recordatorio_quedan_en_el_historial()
    {
        var p = Prestamo();

        p.RegistrarContratoGenerado("a/b.pdf", 2, Ahora);
        var contrato = p.RegistrarContratoFirmado("a/c.jpg", "image/jpeg", Ahora);
        p.RegistrarRecordatorio(p.CuotaMasAntigua!, Ahora);

        contrato.Should().BeEquivalentTo(new
        {
            PdfGeneradoRuta = "a/b.pdf",
            PlantillaVersionUsada = (int?)2,
            ArchivoFirmadoTipo = "image/jpeg",
        });
        p.Eventos.Select(e => e.Tipo).Should().Contain(
            [TipoEvento.ContratoGenerado, TipoEvento.ContratoAdjuntado, TipoEvento.RecordatorioAbierto]);
        p.Revision.Should().Be(0);
    }
}
