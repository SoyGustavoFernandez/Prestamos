using System.Globalization;
using Prestamos.Domain.Common;

namespace Prestamos.Domain.Prestamos;

/// <summary>Una línea de la vista previa de aplicación de un pago (RN-06).</summary>
public sealed record LineaAplicacion(Cuota Cuota, decimal SaldoAntes, decimal Interes, decimal Capital)
{
    public decimal SaldoDespues => SaldoAntes - Interes - Capital;

    public EstadoCuota EstadoResultante => SaldoDespues == 0 ? EstadoCuota.Pagada : EstadoCuota.Parcial;
}

public sealed record VistaProrroga(decimal Monto, Cuota CuotaActual, int NumeroNuevo, DateOnly NuevaFecha, bool FechaEditable);

/// <summary>Lo que un pago total anticipado hace en una cuota.</summary>
public sealed record LineaLiquidacion(Cuota Cuota, decimal Interes, decimal Capital, decimal Condonado);

/// <summary>Desglose del pago total anticipado (RN-15).</summary>
public sealed record VistaLiquidacion(
    decimal SaldoVencido,
    decimal InteresMes,
    decimal Capital,
    decimal InteresAdelantado,
    decimal Monto,
    decimal InteresPerdonado,
    DateOnly? PeriodoDesde,
    DateOnly? PeriodoHasta,
    int DiasTranscurridos,
    int DiasPeriodo,
    IReadOnlyList<LineaLiquidacion> Lineas);

/// <summary>Agregado raíz. Cronograma, pagos, prórroga, renovación y anulaciones se calculan aquí.</summary>
public sealed class Prestamo : EntidadDeTenant
{
    private readonly List<Cuota> _cuotas = [];
    private readonly List<Pago> _pagos = [];
    private readonly List<EventoPrestamo> _eventos = [];

    private Prestamo()
    {
    }

    public string Codigo { get; private set; } = string.Empty;

    public Guid ClienteId { get; private set; }

    public decimal Capital { get; private set; }

    public TipoInteres TipoInteres { get; private set; }

    public decimal? TasaInteres { get; private set; }

    public decimal InteresTotal { get; private set; }

    public decimal Total { get; private set; }

    public Modalidad Modalidad { get; private set; }

    public ReglaMensual? ReglaMensual { get; private set; }

    /// <summary>Con <see cref="Prestamos.FormaPagoCapital.AlFinal"/> la tasa es mensual (RN-15).</summary>
    public FormaPagoCapital FormaPagoCapital { get; private set; }

    public int? DiaPagoMensual { get; private set; }

    /// <summary>Cuotas originales; no cambia con las prórrogas (D-F01).</summary>
    public int NumeroCuotas { get; private set; }

    public decimal? MontoCuotaManual { get; private set; }

    public decimal PasoRedondeoAplicado { get; private set; }

    public DateOnly FechaEntrega { get; private set; }

    public DateOnly FechaPrimeraCuota { get; private set; }

    public decimal EfectivoEntregado { get; private set; }

    public EstadoPrestamo Estado { get; private set; } = EstadoPrestamo.Activo;

    public int NumeroProrrogas { get; private set; }

    public Guid? PrestamoOrigenId { get; private set; }

    public Guid? PrestamoRenovacionId { get; private set; }

    public string? Notas { get; private set; }

    /// <summary>Se incrementa con cada cambio de cuotas o pagos para que cambie el rowversion.</summary>
    public int Revision { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public Contrato? Contrato { get; private set; }

    public IReadOnlyCollection<Cuota> Cuotas => _cuotas;

    public IReadOnlyCollection<Pago> Pagos => _pagos;

    public IReadOnlyCollection<EventoPrestamo> Eventos => _eventos;

    // ---------- Derivados ----------

    public bool EstaVigente => Estado is EstadoPrestamo.Activo or EstadoPrestamo.Prorrogado;

    public bool EsPagoUnico => Modalidad == Modalidad.FechaLibre || (Modalidad == Modalidad.Mensual && NumeroCuotas == 1);

    public IEnumerable<Cuota> CuotasAbiertas =>
        _cuotas.Where(c => c.EstaAbierta).OrderBy(c => c.FechaVencimiento).ThenBy(c => c.Numero);

    public Cuota? CuotaMasAntigua => CuotasAbiertas.FirstOrDefault();

    public decimal SaldoPendiente => _cuotas.Sum(c => c.Saldo);

    public decimal CapitalPendiente => _cuotas.Sum(c => c.CapitalPendiente);

    public decimal InteresPendiente => _cuotas.Sum(c => c.InteresPendiente);

    public decimal InteresCondonado => _cuotas.Sum(c => c.InteresCondonado);

    public decimal TotalPagado => _pagos.Where(p => !p.Anulado).Sum(p => p.Monto);

    public decimal InteresCobrado => _pagos.Where(p => !p.Anulado).Sum(p => p.Aplicaciones.Sum(a => a.MontoInteres));

    public DateOnly? ProximoVencimiento => CuotaMasAntigua?.FechaVencimiento;

    public int CuotasPagadas => _cuotas.Count(c => c.Estado == EstadoCuota.Pagada);

    public int TotalCuotas => _cuotas.Where(c => c.Estado != EstadoCuota.Anulada).Select(c => c.Numero)
        .DefaultIfEmpty(NumeroCuotas).Max();

    public bool EstaAtrasado(DateOnly hoy) => _cuotas.Any(c => c.EstaVencida(hoy));

    public int DiasAtraso(DateOnly hoy) => _cuotas.Select(c => c.DiasAtraso(hoy)).DefaultIfEmpty(0).Max();

    public decimal MontoVencido(DateOnly hoy) => _cuotas.Where(c => c.EstaVencida(hoy)).Sum(c => c.Saldo);

    public bool TienePagosValidos => _pagos.Any(p => !p.Anulado);

    /// <summary>Pago único (RN-08) o, con capital al final, cuando solo queda la última cuota (RN-15).</summary>
    public bool PuedeProrrogar => EstaVigente
        && ((EsPagoUnico && CuotaMasAntigua is { PagadoCapital: 0 })
            || (FormaPagoCapital == FormaPagoCapital.AlFinal
                && CuotasAbiertas.ToList() is [{ MontoCapital: > 0, PagadoCapital: 0 }]));

    public bool PuedeLiquidar => EstaVigente && FormaPagoCapital == FormaPagoCapital.AlFinal && SaldoPendiente > 0;

    public bool PuedeAnular => EstaVigente && !TienePagosValidos;

    // ---------- Creación ----------

    public static Prestamo Crear(string codigo, Guid clienteId, CondicionesPrestamo condiciones, string? notas,
        DateTimeOffset ahora)
    {
        var cronograma = Cronograma.Generar(condiciones);
        var prestamo = new Prestamo
        {
            Codigo = codigo,
            ClienteId = clienteId,
            Capital = condiciones.Capital,
            TipoInteres = condiciones.TipoInteres,
            TasaInteres = condiciones.TipoInteres == TipoInteres.Tasa ? condiciones.TasaInteres : null,
            InteresTotal = cronograma.InteresTotal,
            Total = cronograma.Total,
            Modalidad = condiciones.Modalidad,
            ReglaMensual = condiciones.Modalidad == Modalidad.Mensual ? condiciones.ReglaMensual : null,
            DiaPagoMensual = condiciones.Modalidad == Modalidad.Mensual && condiciones.ReglaMensual == Prestamos.ReglaMensual.DiaFijo
                ? condiciones.DiaPagoMensual
                : null,
            FormaPagoCapital = condiciones.FormaPagoCapital,
            NumeroCuotas = condiciones.NumeroCuotas,
            MontoCuotaManual = condiciones.MontoCuotaManual,
            PasoRedondeoAplicado = condiciones.PasoRedondeo,
            FechaEntrega = condiciones.FechaEntrega,
            FechaPrimeraCuota = cronograma.FechaPrimera,
            EfectivoEntregado = condiciones.Capital,
            Notas = string.IsNullOrWhiteSpace(notas) ? null : notas.Trim(),
        };

        prestamo._cuotas.AddRange(cronograma.Cuotas.Select(c =>
            new Cuota(prestamo.Id, c.Numero, c.Fecha, c.Capital, c.Interes)));
        prestamo.Evento(TipoEvento.Creado, ahora,
            $"Préstamo {codigo} creado: capital S/ {Dinero.Formatear(prestamo.Capital)}, total S/ {Dinero.Formatear(prestamo.Total)}.");
        return prestamo;
    }

    // ---------- Pagos (RN-06) ----------

    public IReadOnlyList<LineaAplicacion> PrevisualizarPago(decimal monto)
    {
        ExigirVigente();
        if (monto <= 0 || Dinero.Redondear(monto) != monto)
        {
            throw new DomainException("monto_invalido", "El monto debe ser mayor a 0 y tener como máximo 2 decimales.");
        }

        var saldo = SaldoPendiente;
        if (monto > saldo)
        {
            throw new DomainException(
                "pago_excede_saldo",
                $"El pago supera el saldo pendiente de S/ {Dinero.Formatear(saldo)}.",
                new Dictionary<string, object?> { ["saldoPendiente"] = saldo });
        }

        var lineas = new List<LineaAplicacion>();
        var restante = monto;
        foreach (var cuota in CuotasAbiertas)
        {
            if (restante == 0)
            {
                break;
            }

            var interes = Math.Min(restante, cuota.InteresPendiente);
            restante -= interes;
            var capital = Math.Min(restante, cuota.CapitalPendiente);
            restante -= capital;
            lineas.Add(new LineaAplicacion(cuota, cuota.Saldo, interes, capital));
        }

        return lineas;
    }

    public Pago RegistrarPago(decimal monto, DateOnly fechaPago, MedioPago medio, string? nota, DateOnly hoy,
        DateTimeOffset ahora, Idempotencia? idempotencia = null)
    {
        var lineas = PrevisualizarPago(monto);
        ValidarPagoManual(fechaPago, medio, hoy);

        var pago = new Pago(Id, fechaPago, monto, medio, TipoPago.Normal, nota, idempotencia);
        Aplicar(pago, lineas, fechaPago);
        _pagos.Add(pago);
        Revision++;
        Evento(TipoEvento.PagoRegistrado, ahora, $"Pago de S/ {Dinero.Formatear(monto)} ({medio}).");

        if (SaldoPendiente == 0)
        {
            Estado = EstadoPrestamo.Cancelado;
            Evento(TipoEvento.Cancelado, ahora, "Préstamo cancelado.");
        }

        return pago;
    }

    // ---------- Pago total anticipado (RN-15) ----------

    public VistaLiquidacion VistaPreviaLiquidacion(DateOnly fechaPago, CalculoInteres calculo, DateOnly hoy)
    {
        ExigirVigente();
        if (!PuedeLiquidar)
        {
            throw new DomainException("liquidacion_no_disponible",
                "El pago total anticipado solo aplica a préstamos con el capital al final.");
        }

        ExigirFechaPago(fechaPago, hoy);

        // El mes en curso es la primera cuota que vence desde la fecha de pago; también puede ser una ya prorrogada.
        var cronograma = _cuotas.Where(c => c.Estado != EstadoCuota.Anulada)
            .OrderBy(c => c.FechaVencimiento).ThenBy(c => c.Numero).ToList();
        var indice = cronograma.FindIndex(c => c.FechaVencimiento >= fechaPago);
        var actual = indice < 0 ? null : cronograma[indice];
        DateOnly? desde = actual is null ? null : indice == 0 ? FechaEntrega : cronograma[indice - 1].FechaVencimiento;
        var diasPeriodo = actual is null ? 0 : Math.Max(0, actual.FechaVencimiento.DayNumber - desde!.Value.DayNumber);
        var dias = actual is null ? 0 : Math.Clamp(fechaPago.DayNumber - desde!.Value.DayNumber, 0, diasPeriodo);

        var vencidas = cronograma.Where(c => c.EstaAbierta && c.FechaVencimiento < fechaPago).ToList();
        var saldoVencido = vencidas.Sum(c => c.Saldo);
        var interesMes = 0m;
        if (actual is { EstaAbierta: true })
        {
            var interes = actual.MontoInteres;
            if (calculo == CalculoInteres.PorDias && dias < diasPeriodo)
            {
                interes = Math.Min(interes,
                    new Dinero(actual.MontoInteres * dias / diasPeriodo).TechoAlPaso(PasoRedondeoAplicado).Valor);
            }

            interesMes = Math.Max(0, interes - actual.PagadoInteres);
        }

        var posteriores = indice < 0 ? [] : cronograma.Skip(indice + 1).Where(c => c.Estado != EstadoCuota.Prorrogada).ToList();
        var capital = cronograma.Where(c => c.EstaAbierta && c.FechaVencimiento >= fechaPago).Sum(c => c.CapitalPendiente);

        // El interés ya adelantado de meses posteriores se descuenta, sin devolver dinero.
        var adelantado = Math.Min(posteriores.Sum(c => c.PagadoInteres), saldoVencido + interesMes + capital);

        var lineas = vencidas.Select(c => new LineaLiquidacion(c, c.InteresPendiente, c.CapitalPendiente, 0)).ToList();
        if (actual is { EstaAbierta: true })
        {
            lineas.Add(new LineaLiquidacion(actual, interesMes, actual.CapitalPendiente, actual.InteresPendiente - interesMes));
        }

        var porDescontar = adelantado;
        foreach (var cuota in posteriores)
        {
            var credito = Math.Min(porDescontar, cuota.PagadoInteres);
            porDescontar -= credito;
            var linea = new LineaLiquidacion(cuota, -credito, cuota.CapitalPendiente, cuota.InteresPendiente + credito);
            if (linea.Interes != 0 || linea.Capital != 0 || linea.Condonado != 0)
            {
                lineas.Add(linea);
            }
        }

        return new VistaLiquidacion(
            saldoVencido, interesMes, capital, adelantado, saldoVencido + interesMes + capital - adelantado,
            lineas.Sum(l => l.Condonado), desde, actual?.FechaVencimiento, dias, diasPeriodo, lineas);
    }

    public Pago Liquidar(DateOnly fechaPago, MedioPago medio, string? nota, CalculoInteres calculo, DateOnly hoy,
        DateTimeOffset ahora, Idempotencia? idempotencia = null)
    {
        var vista = VistaPreviaLiquidacion(fechaPago, calculo, hoy);
        ValidarPagoManual(fechaPago, medio, hoy);

        var pago = new Pago(Id, fechaPago, vista.Monto, vista.Monto == 0 ? MedioPago.Otro : medio,
            TipoPago.LiquidacionAnticipada, nota, idempotencia);
        foreach (var l in vista.Lineas)
        {
            pago.Aplicar(l.Cuota.Id, l.Interes, l.Capital, l.Condonado);
            l.Cuota.Aplicar(l.Interes, l.Capital, fechaPago, l.Condonado);
        }

        _pagos.Add(pago);
        Estado = EstadoPrestamo.Cancelado;
        Revision++;
        Evento(TipoEvento.PagoRegistrado, ahora,
            $"Pago total anticipado de S/ {Dinero.Formatear(vista.Monto)}; interés perdonado S/ {Dinero.Formatear(vista.InteresPerdonado)}.");
        Evento(TipoEvento.Cancelado, ahora, "Préstamo cancelado.");
        return pago;
    }

    /// <summary>Por qué no se puede anular el pago; null si se puede.</summary>
    public DomainException? MotivoNoAnulable(Pago pago)
    {
        if (pago.Anulado || pago.Tipo == TipoPago.LiquidacionRenovacion
            || Estado is EstadoPrestamo.Renovado or EstadoPrestamo.Anulado)
        {
            return new DomainException("pago_no_anulable", "Este pago no se puede anular.");
        }

        // La liquidación se calculó sobre los pagos anteriores: primero se anula ella.
        if (pago.Tipo != TipoPago.LiquidacionAnticipada
            && _pagos.Any(p => !p.Anulado && p.Tipo == TipoPago.LiquidacionAnticipada))
        {
            return new DomainException("pago_no_anulable", "Anule primero el pago total anticipado.");
        }

        if (pago.Tipo == TipoPago.SoloInteres)
        {
            var generada = _cuotas.Single(c => c.Id == pago.CuotaGeneradaId);
            var ultima = generada.Numero == _cuotas.Where(c => c.Estado != EstadoCuota.Anulada).Max(c => c.Numero);
            var conPagos = _pagos.Any(p => !p.Anulado && p.Aplicaciones.Any(a => a.CuotaId == generada.Id));
            if (!ultima || !generada.EstaAbierta || conPagos)
            {
                return ProrrogaConPagosPosteriores();
            }
        }
        else if (pago.Aplicaciones.Any(a => _cuotas.Single(c => c.Id == a.CuotaId).Estado == EstadoCuota.Prorrogada))
        {
            return ProrrogaConPagosPosteriores();
        }

        return null;
    }

    public void AnularPago(Guid pagoId, string motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        var pago = _pagos.SingleOrDefault(p => p.Id == pagoId)
            ?? throw new DomainException("pago_no_anulable", "El pago no pertenece a este préstamo.");
        if (MotivoNoAnulable(pago) is { } error)
        {
            throw error;
        }

        ExigirMotivo(motivo);
        if (pago.Tipo == TipoPago.SoloInteres)
        {
            _cuotas.Single(c => c.Id == pago.CuotaGeneradaId).Anular();
            var prorrogada = _cuotas.Single(c => c.Id == pago.CuotaProrrogadaId);
            Revertir(pago);
            prorrogada.Revertir(0, 0);
            NumeroProrrogas--;
        }
        else
        {
            Revertir(pago);
        }

        pago.Anular(motivo.Trim(), usuarioId, ahora);
        Estado = NumeroProrrogas > 0 ? EstadoPrestamo.Prorrogado : EstadoPrestamo.Activo;
        Revision++;
        Evento(TipoEvento.PagoAnulado, ahora, $"Pago de S/ {Dinero.Formatear(pago.Monto)} anulado: {motivo.Trim()}");
    }

    public void Anular(string motivo, DateTimeOffset ahora)
    {
        ExigirVigente();
        if (TienePagosValidos)
        {
            throw new DomainException("prestamo_con_pagos", "No se puede anular un préstamo con pagos registrados.");
        }

        ExigirMotivo(motivo);
        foreach (var cuota in _cuotas)
        {
            cuota.Anular();
        }

        Estado = EstadoPrestamo.Anulado;
        Revision++;
        Evento(TipoEvento.Anulado, ahora, $"Préstamo anulado: {motivo.Trim()}");
    }

    // ---------- Prórroga (RN-08) ----------

    public VistaProrroga VistaPreviaProrroga(DateOnly? nuevaFecha, int mesesFechaLibre)
    {
        ExigirVigente();
        var cuota = CuotaMasAntigua;
        if (!PuedeProrrogar || cuota is null)
        {
            throw new DomainException("prorroga_no_disponible",
                "Solo se puede pagar solo interés en préstamos de pago único, o con capital al final cuando queda la última cuota, sin capital pagado.");
        }

        var editable = Modalidad == Modalidad.FechaLibre;
        DateOnly fecha;
        if (nuevaFecha is { } elegida)
        {
            if (!editable || elegida <= cuota.FechaVencimiento)
            {
                throw new DomainException("fecha_no_editable",
                    "La nueva fecha solo se puede elegir en fecha libre y debe ser posterior al vencimiento actual.");
            }

            fecha = elegida;
        }
        else
        {
            fecha = editable
                ? cuota.FechaVencimiento.AddMonths(mesesFechaLibre)
                : Cronograma.EnMes(cuota.FechaVencimiento.AddMonths(1), ReglaMensual!.Value, DiaPagoMensual);
        }

        return new VistaProrroga(cuota.InteresPendiente, cuota, _cuotas.Max(c => c.Numero) + 1, fecha, editable);
    }

    public Pago Prorrogar(DateOnly fechaPago, MedioPago medio, string? nota, DateOnly? nuevaFecha, int mesesFechaLibre,
        DateOnly hoy, DateTimeOffset ahora, Idempotencia? idempotencia = null)
    {
        var vista = VistaPreviaProrroga(nuevaFecha, mesesFechaLibre);
        ValidarPagoManual(fechaPago, medio, hoy);
        var cuota = vista.CuotaActual;

        var pago = new Pago(Id, fechaPago, vista.Monto, vista.Monto == 0 ? MedioPago.Otro : medio, TipoPago.SoloInteres,
            nota, idempotencia);
        if (vista.Monto > 0)
        {
            pago.Aplicar(cuota.Id, vista.Monto, 0);
            cuota.Aplicar(vista.Monto, 0, fechaPago);
        }

        cuota.Prorrogar();
        var nueva = new Cuota(Id, vista.NumeroNuevo, vista.NuevaFecha, cuota.MontoCapital, cuota.MontoInteres);
        _cuotas.Add(nueva);
        pago.RegistrarProrroga(cuota.Id, nueva.Id);
        _pagos.Add(pago);

        Estado = EstadoPrestamo.Prorrogado;
        NumeroProrrogas++;
        Revision++;
        Evento(TipoEvento.Prorrogado, ahora,
            $"Prórroga: interés pagado S/ {Dinero.Formatear(vista.Monto)}; nuevo vencimiento {Fecha(vista.NuevaFecha)}.");
        return pago;
    }

    // ---------- Renovación (RN-09) ----------

    public (decimal SaldoADescontar, decimal EfectivoEntregado) CalcularRenovacion(decimal capitalNuevo)
    {
        ExigirVigente();
        var saldo = SaldoPendiente;
        var efectivo = capitalNuevo - saldo;
        if (efectivo <= 0)
        {
            throw new DomainException(
                "renovacion_efectivo_insuficiente",
                $"El nuevo capital debe ser mayor que el saldo pendiente de S/ {Dinero.Formatear(saldo)}.",
                new Dictionary<string, object?> { ["saldoADescontar"] = saldo });
        }

        return (saldo, efectivo);
    }

    /// <summary>Liquida este préstamo y devuelve el nuevo. Quien llama guarda ambos en una transacción.</summary>
    public Prestamo Renovar(string codigo, CondicionesPrestamo condiciones, string? notas, DateTimeOffset ahora,
        Idempotencia? idempotencia = null)
    {
        var (saldo, efectivo) = CalcularRenovacion(condiciones.Capital);
        var fecha = condiciones.FechaEntrega;
        if (fecha < FechaEntrega)
        {
            throw new DomainException("condiciones_invalidas",
                "La entrega del nuevo préstamo no puede ser anterior a la del préstamo que se renueva.");
        }

        var nuevo = Crear(codigo, ClienteId, condiciones, notas, ahora);
        nuevo.PrestamoOrigenId = Id;
        nuevo.EfectivoEntregado = efectivo;

        var pago = new Pago(Id, fecha, saldo, MedioPago.LiquidacionRenovacion, TipoPago.LiquidacionRenovacion, null,
            idempotencia);
        Aplicar(pago, PrevisualizarPago(saldo), fecha);
        pago.RegistrarRenovacion(nuevo.Id);
        _pagos.Add(pago);

        Estado = EstadoPrestamo.Renovado;
        PrestamoRenovacionId = nuevo.Id;
        Revision++;
        Evento(TipoEvento.Renovado, ahora, $"Renovado por {codigo}; saldo descontado S/ {Dinero.Formatear(saldo)}.");
        return nuevo;
    }

    /// <summary>Al anular el préstamo nuevo: anula la liquidación y reactiva este (D-F05).</summary>
    public void RevertirRenovacion(Guid prestamoNuevoId, Guid? usuarioId, DateTimeOffset ahora)
    {
        var liquidacion = _pagos.Single(p => !p.Anulado && p.PrestamoGeneradoId == prestamoNuevoId);
        Revertir(liquidacion);
        liquidacion.Anular("Se anuló el préstamo de la renovación.", usuarioId, ahora);
        PrestamoRenovacionId = null;
        Estado = NumeroProrrogas > 0 ? EstadoPrestamo.Prorrogado : EstadoPrestamo.Activo;
        Revision++;
        Evento(TipoEvento.PagoAnulado, ahora, "Renovación revertida; el préstamo vuelve a estar vigente.");
    }

    // ---------- Otros ----------

    /// <summary>Corrige un error de registro (RN-10). Devuelve la fecha anterior.</summary>
    public DateOnly CorregirFecha(Guid cuotaId, DateOnly nuevaFecha, string motivo, DateTimeOffset ahora)
    {
        var cuota = _cuotas.SingleOrDefault(c => c.Id == cuotaId);
        if (!EstaVigente || cuota is null || !cuota.EstaAbierta)
        {
            throw new DomainException("cuota_no_corregible",
                "Solo se corrigen cuotas pendientes o parciales de préstamos vigentes.");
        }

        if (nuevaFecha < FechaEntrega || nuevaFecha == cuota.FechaVencimiento)
        {
            throw new DomainException("fecha_invalida",
                "La nueva fecha debe ser distinta y no anterior a la entrega.");
        }

        ExigirMotivo(motivo);
        var anterior = cuota.FechaVencimiento;
        cuota.CambiarFecha(nuevaFecha);
        Revision++;
        Evento(TipoEvento.FechaCorregida, ahora,
            $"Cuota {cuota.Numero}: fecha {Fecha(anterior)} → {Fecha(nuevaFecha)}. Motivo: {motivo.Trim()}");
        return anterior;
    }

    public void RegistrarRecordatorio(Cuota cuota, DateTimeOffset ahora) =>
        Evento(TipoEvento.RecordatorioAbierto, ahora, $"Recordatorio abierto para la cuota {cuota.Numero}.");

    public Contrato RegistrarContratoGenerado(string ruta, int version, DateTimeOffset ahora)
    {
        ExigirNoAnulado();
        Contrato ??= new Contrato(Id);
        Contrato.Generado(ruta, version, ahora);
        Evento(TipoEvento.ContratoGenerado, ahora, $"Contrato generado con la plantilla v{version}.");
        return Contrato;
    }

    public Contrato RegistrarContratoFirmado(string ruta, string tipo, DateTimeOffset ahora)
    {
        Contrato ??= new Contrato(Id);
        Contrato.Adjuntado(ruta, tipo, ahora);
        Evento(TipoEvento.ContratoAdjuntado, ahora, "Contrato firmado adjuntado.");
        return Contrato;
    }

    public void ExigirNoAnulado()
    {
        if (Estado == EstadoPrestamo.Anulado)
        {
            throw new DomainException("prestamo_anulado", "El préstamo está anulado.");
        }
    }

    private static DomainException ProrrogaConPagosPosteriores() => new(
        "prorroga_con_pagos_posteriores",
        "Anule primero los pagos o prórrogas posteriores.");

    private static string Fecha(DateOnly fecha) => fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static void ExigirMotivo(string motivo)
    {
        if ((motivo?.Trim().Length ?? 0) is < 3 or > 250)
        {
            throw new DomainException("motivo_invalido", "El motivo debe tener entre 3 y 250 caracteres.");
        }
    }

    private void ExigirVigente()
    {
        if (!EstaVigente)
        {
            throw new DomainException("prestamo_no_vigente", "El préstamo no está vigente.");
        }
    }

    private void ExigirFechaPago(DateOnly fechaPago, DateOnly hoy)
    {
        if (fechaPago > hoy || fechaPago < FechaEntrega)
        {
            throw new DomainException("fecha_pago_invalida", "La fecha de pago debe estar entre la entrega y hoy.");
        }
    }

    private void ValidarPagoManual(DateOnly fechaPago, MedioPago medio, DateOnly hoy)
    {
        ExigirFechaPago(fechaPago, hoy);
        if (medio == MedioPago.LiquidacionRenovacion)
        {
            throw new DomainException("medio_invalido", "Medio de pago no válido.");
        }
    }

    private void Aplicar(Pago pago, IReadOnlyList<LineaAplicacion> lineas, DateOnly fecha)
    {
        foreach (var linea in lineas)
        {
            pago.Aplicar(linea.Cuota.Id, linea.Interes, linea.Capital);
            linea.Cuota.Aplicar(linea.Interes, linea.Capital, fecha);
        }
    }

    private void Revertir(Pago pago)
    {
        foreach (var a in pago.Aplicaciones)
        {
            _cuotas.Single(c => c.Id == a.CuotaId).Revertir(a.MontoInteres, a.MontoCapital, a.InteresCondonado);
        }
    }

    private void Evento(TipoEvento tipo, DateTimeOffset ahora, string descripcion) =>
        _eventos.Add(new EventoPrestamo(Id, tipo, ahora, descripcion));
}
