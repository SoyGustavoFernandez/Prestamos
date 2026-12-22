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

/// <summary>Cómo se devuelve el capital: repartido en las cuotas o todo en la última (RN-15).</summary>
public enum FormaPagoCapital
{
    Repartido,
    AlFinal,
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
    LiquidacionAnticipada,
}

/// <summary>Cómo se cobra el interés del mes en curso al pagar todo antes (RN-15).</summary>
public enum CalculoInteres
{
    MesCompleto,
    PorDias,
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
