using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Dtos;

// Formas exactas de docs/contrato-api.md (JSON camelCase). Los campos "?" van siempre presentes.

public sealed record Paginado<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

// ---------- Configuración ----------

public sealed record ConfiguracionDto
{
    public string NombreNegocio { get; init; } = string.Empty;

    public IReadOnlyList<decimal> TasasDisponibles { get; init; } = [];

    public decimal PasoRedondeo { get; init; }

    public string ZonaHoraria { get; init; } = string.Empty;

    public int PeriodoProrrogaFechaLibreMeses { get; init; }

    public int DiasAvisoPrevio { get; init; }

    public string? PrestamistaNombre { get; init; }

    public string? PrestamistaDni { get; init; }

    public string? PrestamistaDireccion { get; init; }
}

public sealed record PlantillaMensajeDto(TipoMensaje Tipo, string Contenido, bool EsPredeterminada);

// ---------- Clientes ----------

public sealed record ClienteInput
{
    public string Nombres { get; init; } = string.Empty;

    public string Apellidos { get; init; } = string.Empty;

    public string? Dni { get; init; }

    public string Telefono { get; init; } = string.Empty;

    public string? Direccion { get; init; }

    public string? Referencia { get; init; }

    public string? Notas { get; init; }
}

public sealed record ClienteDto(
    string Nombres,
    string Apellidos,
    string? Dni,
    string Telefono,
    string? Direccion,
    string? Referencia,
    string? Notas,
    Guid Id,
    string NombreCompleto,
    bool Activo,
    DateTimeOffset CreadoEn);

public sealed record ClienteResumenDto(
    Guid Id,
    string Nombres,
    string Apellidos,
    string NombreCompleto,
    string? Dni,
    string Telefono,
    bool Activo,
    int PrestamosVigentes,
    decimal SaldoPendiente,
    bool EstaAtrasado);

public sealed record TotalesClienteDto(
    int PrestamosVigentes,
    int PrestamosTotales,
    decimal SaldoPendiente,
    decimal CapitalPendiente,
    decimal MontoVencido);

public sealed record ClienteDetalleDto(
    string Nombres,
    string Apellidos,
    string? Dni,
    string Telefono,
    string? Direccion,
    string? Referencia,
    string? Notas,
    Guid Id,
    string NombreCompleto,
    bool Activo,
    DateTimeOffset CreadoEn,
    TotalesClienteDto Totales,
    IReadOnlyList<PrestamoResumenDto> Prestamos);

// ---------- Préstamos ----------

public record CondicionesInput
{
    public decimal Capital { get; init; }

    public TipoInteres? TipoInteres { get; init; }

    public decimal? TasaInteres { get; init; }

    public decimal? TotalManual { get; init; }

    public Modalidad? Modalidad { get; init; }

    public ReglaMensual? ReglaMensual { get; init; }

    public int? DiaPagoMensual { get; init; }

    public int NumeroCuotas { get; init; }

    public decimal? MontoCuotaManual { get; init; }

    /// <summary>Opcional; si se omite, el capital va repartido en las cuotas (RN-15).</summary>
    public FormaPagoCapital? FormaPagoCapital { get; init; }

    public DateOnly FechaEntrega { get; init; }

    public DateOnly? FechaPrimeraCuota { get; init; }

    public string? Notas { get; init; }
}

public sealed record CuotaPreviewDto(int Numero, DateOnly FechaVencimiento, decimal Monto, decimal MontoCapital, decimal MontoInteres);

public sealed record CronogramaPreviewDto(
    decimal Capital,
    decimal InteresTotal,
    decimal Total,
    decimal PasoRedondeo,
    int NumeroCuotas,
    decimal MontoCuota,
    decimal MontoUltimaCuota,
    DateOnly FechaPrimeraCuota,
    DateOnly FechaUltimaCuota,
    decimal EfectivoEntregado,
    bool EsPagoUnico,
    IReadOnlyList<CuotaPreviewDto> Cuotas);

public sealed record PrestamoResumenDto(
    Guid Id,
    string Codigo,
    Guid ClienteId,
    string ClienteNombre,
    decimal Capital,
    decimal Total,
    decimal SaldoPendiente,
    Modalidad Modalidad,
    EstadoPrestamo Estado,
    DateOnly FechaEntrega,
    DateOnly? ProximoVencimiento,
    int CuotasPagadas,
    int TotalCuotas,
    bool EstaAtrasado,
    int DiasAtraso,
    decimal MontoVencido);

public sealed record ClientePrestamoDto(Guid Id, string NombreCompleto, string? Dni, string Telefono);

public sealed record AccionesDto(bool PuedeRegistrarPago, bool PuedeProrrogar, bool PuedeRenovar, bool PuedeAnular, bool PuedeLiquidar);

public sealed record CuotaDto(
    Guid Id,
    int Numero,
    DateOnly FechaVencimiento,
    DateOnly FechaVencimientoOriginal,
    decimal Monto,
    decimal MontoCapital,
    decimal MontoInteres,
    decimal PagadoCapital,
    decimal PagadoInteres,
    decimal InteresCondonado,
    decimal Saldo,
    EstadoCuota Estado,
    DateOnly? FechaPagoCompleto,
    bool Vencida,
    int DiasAtraso);

public sealed record AplicacionDto(Guid CuotaId, int NumeroCuota, decimal MontoInteres, decimal MontoCapital, decimal InteresCondonado);

public sealed record PagoDto(
    Guid Id,
    DateOnly FechaPago,
    decimal Monto,
    MedioPago Medio,
    TipoPago Tipo,
    string? Nota,
    bool Anulado,
    string? MotivoAnulacion,
    DateTimeOffset? AnuladoEn,
    DateTimeOffset CreadoEn,
    bool PuedeAnular,
    decimal InteresCondonado,
    IReadOnlyList<AplicacionDto> Aplicaciones);

public sealed record EventoDto(Guid Id, TipoEvento Tipo, DateTimeOffset Fecha, string Descripcion);

public sealed record ContratoDto(
    bool TienePdfGenerado,
    int? PlantillaVersionUsada,
    DateTimeOffset? GeneradoEn,
    bool TieneArchivoFirmado,
    string? ArchivoFirmadoTipo,
    DateTimeOffset? AdjuntadoEn);

public sealed record PrestamoDetalleDto(
    Guid Id,
    string Codigo,
    string Version,
    EstadoPrestamo Estado,
    DateTimeOffset CreadoEn,
    ClientePrestamoDto Cliente,
    decimal Capital,
    TipoInteres TipoInteres,
    decimal? TasaInteres,
    decimal InteresTotal,
    decimal Total,
    Modalidad Modalidad,
    ReglaMensual? ReglaMensual,
    int? DiaPagoMensual,
    FormaPagoCapital FormaPagoCapital,
    int NumeroCuotas,
    int TotalCuotas,
    decimal? MontoCuotaManual,
    decimal PasoRedondeo,
    DateOnly FechaEntrega,
    DateOnly FechaPrimeraCuota,
    decimal EfectivoEntregado,
    string? Notas,
    int NumeroProrrogas,
    bool EsPagoUnico,
    Guid? PrestamoOrigenId,
    Guid? PrestamoRenovacionId,
    decimal SaldoPendiente,
    decimal CapitalPendiente,
    decimal InteresPendiente,
    decimal TotalPagado,
    decimal InteresCobrado,
    decimal InteresCondonado,
    DateOnly? ProximoVencimiento,
    int CuotasPagadas,
    bool EstaAtrasado,
    int DiasAtraso,
    decimal MontoVencido,
    decimal MontoSugerido,
    AccionesDto Acciones,
    IReadOnlyList<CuotaDto> Cuotas,
    IReadOnlyList<PagoDto> Pagos,
    IReadOnlyList<EventoDto> Eventos,
    ContratoDto? Contrato);

// ---------- Pagos, prórroga, renovación ----------

public sealed record AplicacionPreviewDto(
    Guid CuotaId,
    int Numero,
    DateOnly FechaVencimiento,
    decimal SaldoAntes,
    decimal MontoInteres,
    decimal MontoCapital,
    decimal SaldoDespues,
    EstadoCuota EstadoResultante);

public sealed record PagoPreviewDto(
    decimal Monto,
    decimal SaldoAntes,
    decimal SaldoDespues,
    bool CancelaPrestamo,
    IReadOnlyList<AplicacionPreviewDto> Aplicaciones);

public sealed record LiquidacionPreviewDto(
    decimal SaldoVencido,
    decimal InteresMes,
    decimal Capital,
    decimal InteresAdelantado,
    decimal Monto,
    decimal InteresPerdonado,
    DateOnly? PeriodoDesde,
    DateOnly? PeriodoHasta,
    int DiasTranscurridos,
    int DiasPeriodo);

public sealed record PagoYPrestamoDto(PagoDto Pago, PrestamoDetalleDto Prestamo);

public sealed record CuotaActualDto(Guid CuotaId, int Numero, DateOnly FechaVencimiento);

public sealed record NuevaCuotaDto(int Numero, DateOnly FechaVencimiento, decimal Monto, decimal MontoCapital, decimal MontoInteres);

public sealed record ProrrogaPreviewDto(decimal Monto, CuotaActualDto CuotaActual, NuevaCuotaDto NuevaCuota, bool FechaEditable);

public sealed record RenovacionPreviewDto(decimal SaldoADescontar, decimal EfectivoEntregado, CronogramaPreviewDto Cronograma);

public sealed record RenovacionDto(PrestamoDetalleDto PrestamoAnterior, PrestamoDetalleDto PrestamoNuevo);

public sealed record RecordatorioDto(TipoMensaje Tipo, string Mensaje, string Telefono, string Url);

// ---------- Contratos ----------

public sealed record MarcadorDto(string Marcador, string Descripcion);

public sealed record PlantillaContratoDto(int Version, string Contenido, DateTimeOffset ActualizadaEn, IReadOnlyList<MarcadorDto> Marcadores);

public sealed record VersionPlantillaDto(int Version, DateTimeOffset CreadaEn, bool Activa);

// ---------- Tablero y resumen ----------

public sealed record TotalesDto(decimal PorCobrarHoy, decimal TotalVencido, decimal CobradoHoy, decimal CapitalEnLaCalle);

public sealed record ItemCobroDto(
    Guid PrestamoId,
    string PrestamoCodigo,
    Guid CuotaId,
    int NumeroCuota,
    int TotalCuotas,
    Guid ClienteId,
    string ClienteNombre,
    DateOnly FechaVencimiento,
    decimal Monto,
    decimal Saldo,
    int DiasAtraso,
    EstadoCuota EstadoCuota);

public sealed record TableroDto(
    DateOnly Fecha,
    TotalesDto Totales,
    IReadOnlyList<ItemCobroDto> Vencidos,
    IReadOnlyList<ItemCobroDto> Hoy,
    IReadOnlyList<ItemCobroDto> Proximos);

public sealed record PrestamoActivoDto(
    Guid PrestamoId,
    string Codigo,
    Guid ClienteId,
    string ClienteNombre,
    DateOnly? ProximoVencimiento,
    decimal SaldoPendiente,
    decimal MontoVencido,
    bool EstaAtrasado,
    int DiasAtraso);

public sealed record ResumenDiarioDto(
    DateOnly Fecha,
    string ZonaHoraria,
    TotalesDto Totales,
    IReadOnlyList<ItemCobroDto> Vencidas,
    IReadOnlyList<ItemCobroDto> Hoy,
    IReadOnlyList<ItemCobroDto> Proximas,
    IReadOnlyList<PrestamoActivoDto> PrestamosActivos);

// ---------- Tokens de API ----------

public sealed record TokenApiDto(
    Guid Id,
    string Nombre,
    string Prefijo,
    DateTimeOffset CreadoEn,
    DateTimeOffset? UltimoUsoEn,
    DateTimeOffset? RevocadoEn);

public sealed record TokenApiCreadoDto(
    Guid Id,
    string Nombre,
    string Prefijo,
    DateTimeOffset CreadoEn,
    DateTimeOffset? UltimoUsoEn,
    DateTimeOffset? RevocadoEn,
    string Token);
