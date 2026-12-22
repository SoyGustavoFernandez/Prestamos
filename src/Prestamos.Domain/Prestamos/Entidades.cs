using Prestamos.Domain.Common;

namespace Prestamos.Domain.Prestamos;

public sealed class Cuota : EntidadDeTenant
{
    private Cuota()
    {
    }

    internal Cuota(Guid prestamoId, int numero, DateOnly fecha, decimal capital, decimal interes)
    {
        PrestamoId = prestamoId;
        Numero = numero;
        FechaVencimiento = fecha;
        FechaVencimientoOriginal = fecha;
        MontoCapital = capital;
        MontoInteres = interes;
        Monto = capital + interes;
    }

    public Guid PrestamoId { get; private set; }

    public int Numero { get; private set; }

    public DateOnly FechaVencimiento { get; private set; }

    public DateOnly FechaVencimientoOriginal { get; private set; }

    public decimal MontoCapital { get; private set; }

    public decimal MontoInteres { get; private set; }

    public decimal Monto { get; private set; }

    public decimal PagadoCapital { get; private set; }

    public decimal PagadoInteres { get; private set; }

    /// <summary>Interés perdonado por un pago total anticipado (RN-15).</summary>
    public decimal InteresCondonado { get; private set; }

    public EstadoCuota Estado { get; private set; } = EstadoCuota.Pendiente;

    public DateOnly? FechaPagoCompleto { get; private set; }

    /// <summary>Pendiente o Parcial: las únicas con saldo (D-F02).</summary>
    public bool EstaAbierta => Estado is EstadoCuota.Pendiente or EstadoCuota.Parcial;

    public decimal InteresPendiente => EstaAbierta ? MontoInteres - PagadoInteres - InteresCondonado : 0;

    public decimal CapitalPendiente => EstaAbierta ? MontoCapital - PagadoCapital : 0;

    public decimal Saldo => InteresPendiente + CapitalPendiente;

    public bool EstaVencida(DateOnly hoy) => Saldo > 0 && FechaVencimiento < hoy;

    public int DiasAtraso(DateOnly hoy) => EstaVencida(hoy) ? hoy.DayNumber - FechaVencimiento.DayNumber : 0;

    private bool Cubierta => PagadoCapital + PagadoInteres + InteresCondonado >= Monto;

    internal void Aplicar(decimal interes, decimal capital, DateOnly fecha, decimal condonado = 0)
    {
        var yaPagada = Estado == EstadoCuota.Pagada;
        PagadoInteres += interes;
        PagadoCapital += capital;
        InteresCondonado += condonado;
        if (!yaPagada)
        {
            RecalcularEstado(fecha);
        }
    }

    internal void Revertir(decimal interes, decimal capital, decimal condonado = 0)
    {
        PagadoInteres -= interes;
        PagadoCapital -= capital;
        InteresCondonado -= condonado;

        // Cuota que ya estaba pagada antes de la operación que se revierte: conserva estado y fecha.
        if (Estado == EstadoCuota.Pagada && Cubierta)
        {
            return;
        }

        Estado = EstadoCuota.Pendiente;
        FechaPagoCompleto = null;
        RecalcularEstado(null);
    }

    internal void Prorrogar()
    {
        Estado = EstadoCuota.Prorrogada;
        FechaPagoCompleto = null;
    }

    internal void Anular() => Estado = EstadoCuota.Anulada;

    internal void CambiarFecha(DateOnly fecha) => FechaVencimiento = fecha;

    private void RecalcularEstado(DateOnly? fecha)
    {
        if (Cubierta && fecha is not null)
        {
            Estado = EstadoCuota.Pagada;
            FechaPagoCompleto = fecha;
        }
        else
        {
            Estado = PagadoCapital + PagadoInteres == 0 ? EstadoCuota.Pendiente : EstadoCuota.Parcial;
        }
    }
}

/// <summary>Clave de idempotencia del cliente y huella de los datos enviados (D-F15).</summary>
public sealed record Idempotencia(Guid Clave, string Huella);

public sealed class Pago : EntidadDeTenant
{
    private readonly List<AplicacionPago> _aplicaciones = [];

    private Pago()
    {
    }

    internal Pago(Guid prestamoId, DateOnly fecha, decimal monto, MedioPago medio, TipoPago tipo, string? nota,
        Idempotencia? idempotencia)
    {
        PrestamoId = prestamoId;
        FechaPago = fecha;
        Monto = monto;
        Medio = medio;
        Tipo = tipo;
        Nota = string.IsNullOrWhiteSpace(nota) ? null : nota.Trim();
        IdempotencyKey = idempotencia?.Clave;
        IdempotencyHuella = idempotencia?.Huella;
    }

    public Guid PrestamoId { get; private set; }

    public DateOnly FechaPago { get; private set; }

    public decimal Monto { get; private set; }

    public MedioPago Medio { get; private set; }

    public TipoPago Tipo { get; private set; }

    public string? Nota { get; private set; }

    public bool Anulado { get; private set; }

    public string? MotivoAnulacion { get; private set; }

    public DateTimeOffset? AnuladoEn { get; private set; }

    public Guid? AnuladoPor { get; private set; }

    public Guid? IdempotencyKey { get; private set; }

    public string? IdempotencyHuella { get; private set; }

    /// <summary>Solo SoloInteres: cuota que se prorrogó y cuota creada.</summary>
    public Guid? CuotaProrrogadaId { get; private set; }

    public Guid? CuotaGeneradaId { get; private set; }

    /// <summary>Solo LiquidacionRenovacion: préstamo que se creó.</summary>
    public Guid? PrestamoGeneradoId { get; private set; }

    public IReadOnlyCollection<AplicacionPago> Aplicaciones => _aplicaciones;

    public decimal InteresCondonado => _aplicaciones.Sum(a => a.InteresCondonado);

    internal void Aplicar(Guid cuotaId, decimal interes, decimal capital, decimal condonado = 0) =>
        _aplicaciones.Add(new AplicacionPago(Id, cuotaId, interes, capital, condonado));

    internal void RegistrarProrroga(Guid prorrogada, Guid generada)
    {
        CuotaProrrogadaId = prorrogada;
        CuotaGeneradaId = generada;
    }

    internal void RegistrarRenovacion(Guid prestamoNuevoId) => PrestamoGeneradoId = prestamoNuevoId;

    internal void Anular(string motivo, Guid? usuarioId, DateTimeOffset ahora)
    {
        Anulado = true;
        MotivoAnulacion = motivo;
        AnuladoPor = usuarioId;
        AnuladoEn = ahora;
    }
}

public sealed class AplicacionPago : EntidadDeTenant
{
    private AplicacionPago()
    {
    }

    internal AplicacionPago(Guid pagoId, Guid cuotaId, decimal interes, decimal capital, decimal condonado)
    {
        InteresCondonado = condonado;
        PagoId = pagoId;
        CuotaId = cuotaId;
        MontoInteres = interes;
        MontoCapital = capital;
    }

    public Guid PagoId { get; private set; }

    public Guid CuotaId { get; private set; }

    public decimal MontoInteres { get; private set; }

    public decimal MontoCapital { get; private set; }

    public decimal InteresCondonado { get; private set; }
}

public sealed class EventoPrestamo : EntidadDeTenant
{
    private EventoPrestamo()
    {
    }

    internal EventoPrestamo(Guid prestamoId, TipoEvento tipo, DateTimeOffset fecha, string descripcion)
    {
        PrestamoId = prestamoId;
        Tipo = tipo;
        Fecha = fecha;
        Descripcion = descripcion.Length > 500 ? descripcion[..500] : descripcion;
    }

    public Guid PrestamoId { get; private set; }

    public TipoEvento Tipo { get; private set; }

    public DateTimeOffset Fecha { get; private set; }

    public string Descripcion { get; private set; } = string.Empty;
}

public sealed class Contrato : EntidadDeTenant
{
    private Contrato()
    {
    }

    internal Contrato(Guid prestamoId)
    {
        PrestamoId = prestamoId;
    }

    public Guid PrestamoId { get; private set; }

    public string? PdfGeneradoRuta { get; private set; }

    public int? PlantillaVersionUsada { get; private set; }

    public DateTimeOffset? GeneradoEn { get; private set; }

    public string? ArchivoFirmadoRuta { get; private set; }

    public string? ArchivoFirmadoTipo { get; private set; }

    public DateTimeOffset? AdjuntadoEn { get; private set; }

    internal void Generado(string ruta, int version, DateTimeOffset ahora)
    {
        PdfGeneradoRuta = ruta;
        PlantillaVersionUsada = version;
        GeneradoEn = ahora;
    }

    internal void Adjuntado(string ruta, string tipo, DateTimeOffset ahora)
    {
        ArchivoFirmadoRuta = ruta;
        ArchivoFirmadoTipo = tipo;
        AdjuntadoEn = ahora;
    }
}
