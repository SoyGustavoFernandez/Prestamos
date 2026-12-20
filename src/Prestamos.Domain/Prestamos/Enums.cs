namespace Prestamos.Domain.Prestamos;

public enum Modalidad
{
    Diario,
    Semanal,
    Mensual,
    FechaLibre,
}

public enum ReglaMensual
{
    DiaFijo,
    FinDeMes,
}

public enum TipoInteres
{
    Tasa,
    SinInteres,
    Manual,
}

public enum EstadoPrestamo
{
    Activo,
    Prorrogado,
    Cancelado,
    Renovado,
    Anulado,
}

public enum EstadoCuota
{
    Pendiente,
    Parcial,
    Pagada,
    Prorrogada,
    Anulada,
}

public enum MedioPago
{
    Efectivo,
    Yape,
    Plin,
    Transferencia,
    Otro,
    LiquidacionRenovacion,
}

public enum TipoPago
{
    Normal,
    SoloInteres,
    LiquidacionRenovacion,
}

public enum TipoEvento
{
    Creado,
    PagoRegistrado,
    PagoAnulado,
    Prorrogado,
    Renovado,
    FechaCorregida,
    ContratoGenerado,
    ContratoAdjuntado,
    RecordatorioAbierto,
    Cancelado,
    Anulado,
}
