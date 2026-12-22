using Prestamos.Application.Common;
using Prestamos.Application.Dtos;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;

namespace Prestamos.Application.Prestamos;

internal static class Mapeo
{
    public static ClienteDto ADto(this Cliente c) => new(
        c.Nombres, c.Apellidos, c.Dni, c.Telefono, c.Direccion, c.Referencia, c.Notas,
        c.Id, c.NombreCompleto, c.Activo, c.CreadoEn);

    public static CronogramaPreviewDto ADto(this Cronograma c, decimal efectivoEntregado, bool esPagoUnico) => new(
        c.Capital, c.InteresTotal, c.Total, c.PasoRedondeo, c.Cuotas.Count, c.MontoCuota, c.MontoUltimaCuota,
        c.FechaPrimera, c.FechaUltima, efectivoEntregado, esPagoUnico,
        [.. c.Cuotas.Select(x => new CuotaPreviewDto(x.Numero, x.Fecha, x.Monto, x.Capital, x.Interes))]);

    public static ContratoDto? ADto(this Contrato? c) => c is null
        ? null
        : new ContratoDto(
            c.PdfGeneradoRuta is not null, c.PlantillaVersionUsada, c.GeneradoEn,
            c.ArchivoFirmadoRuta is not null, c.ArchivoFirmadoTipo, c.AdjuntadoEn);

    public static PagoDto ADto(this Pago pago, Prestamo prestamo) => new(
        pago.Id, pago.FechaPago, pago.Monto, pago.Medio, pago.Tipo, pago.Nota, pago.Anulado, pago.MotivoAnulacion,
        pago.AnuladoEn, pago.CreadoEn, prestamo.MotivoNoAnulable(pago) is null,
        pago.InteresCondonado,
        [.. pago.Aplicaciones
            .Select(a => new AplicacionDto(
                a.CuotaId, prestamo.Cuotas.Single(c => c.Id == a.CuotaId).Numero, a.MontoInteres, a.MontoCapital,
                a.InteresCondonado))
            .OrderBy(a => a.NumeroCuota)]);

    public static PrestamoDetalleDto ADetalle(this Prestamo p, Cliente cliente, DateOnly hoy) => new(
        p.Id, p.Codigo, Util.Version(p.RowVersion), p.Estado, p.CreadoEn,
        new ClientePrestamoDto(cliente.Id, cliente.NombreCompleto, cliente.Dni, cliente.Telefono),
        p.Capital, p.TipoInteres, p.TasaInteres, p.InteresTotal, p.Total, p.Modalidad, p.ReglaMensual, p.DiaPagoMensual,
        p.FormaPagoCapital,
        p.NumeroCuotas, p.TotalCuotas, p.MontoCuotaManual, p.PasoRedondeoAplicado, p.FechaEntrega, p.FechaPrimeraCuota,
        p.EfectivoEntregado, p.Notas, p.NumeroProrrogas, p.EsPagoUnico, p.PrestamoOrigenId, p.PrestamoRenovacionId,
        p.SaldoPendiente, p.CapitalPendiente, p.InteresPendiente, p.TotalPagado, p.InteresCobrado, p.InteresCondonado,
        p.ProximoVencimiento, p.CuotasPagadas, p.EstaAtrasado(hoy), p.DiasAtraso(hoy), p.MontoVencido(hoy),
        p.CuotaMasAntigua?.Saldo ?? 0,
        new AccionesDto(p.EstaVigente, p.PuedeProrrogar, p.EstaVigente && p.SaldoPendiente > 0 && cliente.Activo, p.PuedeAnular, p.PuedeLiquidar),
        [.. p.Cuotas.OrderBy(c => c.Numero).Select(c => new CuotaDto(
            c.Id, c.Numero, c.FechaVencimiento, c.FechaVencimientoOriginal, c.Monto, c.MontoCapital, c.MontoInteres,
            c.PagadoCapital, c.PagadoInteres, c.InteresCondonado, c.Saldo, c.Estado, c.FechaPagoCompleto, c.EstaVencida(hoy), c.DiasAtraso(hoy)))],
        [.. p.Pagos.OrderByDescending(x => x.CreadoEn).ThenByDescending(x => x.FechaPago).Select(x => x.ADto(p))],
        [.. p.Eventos.OrderByDescending(e => e.Fecha).ThenByDescending(e => e.Id).Select(e => new EventoDto(e.Id, e.Tipo, e.Fecha, e.Descripcion))],
        p.Contrato.ADto());

    public static CondicionesPrestamo ADominio(this CondicionesInput c, decimal pasoRedondeo) => new(
        c.Capital, c.TipoInteres!.Value,
        c.TipoInteres == TipoInteres.Tasa ? c.TasaInteres : null,
        c.TipoInteres == TipoInteres.Manual ? c.TotalManual : null,
        c.Modalidad!.Value, c.ReglaMensual, c.DiaPagoMensual, c.NumeroCuotas,
        c.MontoCuotaManual, c.FechaEntrega, c.FechaPrimeraCuota, pasoRedondeo,
        c.FormaPagoCapital ?? FormaPagoCapital.Repartido);

    public static bool EsPagoUnico(this CondicionesPrestamo c) =>
        c.Modalidad == Modalidad.FechaLibre || (c.Modalidad == Modalidad.Mensual && c.NumeroCuotas == 1);
}
