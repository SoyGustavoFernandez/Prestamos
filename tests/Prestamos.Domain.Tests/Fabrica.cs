using Prestamos.Domain.Prestamos;

namespace Prestamos.Domain.Tests;

internal static class Fabrica
{
    public static readonly DateOnly Hoy = new(2026, 12, 20);
    public static readonly DateTimeOffset Ahora = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);

    public static DateOnly F(int anio, int mes, int dia) => new(anio, mes, dia);

    public static CondicionesPrestamo Condiciones(
        decimal capital = 1000m,
        TipoInteres tipo = TipoInteres.Tasa,
        decimal? tasa = 0.15m,
        decimal? total = null,
        Modalidad modalidad = Modalidad.Diario,
        int cuotas = 30,
        ReglaMensual? regla = null,
        int? dia = null,
        decimal? cuotaManual = null,
        DateOnly? entrega = null,
        DateOnly? primera = null,
        decimal paso = 0.01m) =>
        new(capital, tipo, tipo == TipoInteres.Tasa ? tasa : null, total, modalidad, regla, dia, cuotas, cuotaManual,
            entrega ?? Hoy, primera, paso);

    public static Prestamo Prestamo(CondicionesPrestamo? condiciones = null) =>
        Domain.Prestamos.Prestamo.Crear("P-000001", Guid.NewGuid(), condiciones ?? Condiciones(), null, Ahora);

    /// <summary>Fecha libre de un solo pago.</summary>
    public static Prestamo Libre(decimal capital = 1000m, decimal tasa = 0.15m, DateOnly? entrega = null, DateOnly? vence = null) =>
        Prestamo(Condiciones(capital, tasa == 0 ? TipoInteres.SinInteres : TipoInteres.Tasa, tasa,
            modalidad: Modalidad.FechaLibre, cuotas: 1, entrega: entrega,
            primera: vence ?? (entrega ?? Hoy).AddMonths(1)));

    public static Pago Pagar(this Prestamo p, decimal monto, DateOnly? fecha = null) =>
        p.RegistrarPago(monto, fecha ?? Hoy, MedioPago.Efectivo, null, fecha ?? Hoy, Ahora);

    public static Cuota[] Ordenadas(this Prestamo p) => [.. p.Cuotas.OrderBy(c => c.Numero)];
}
