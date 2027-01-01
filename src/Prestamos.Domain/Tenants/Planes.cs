using Prestamos.Domain.Common;

namespace Prestamos.Domain.Tenants;

public enum TipoPlan
{
    Gratis,
    Pago,
}

/// <summary>
/// Topes del plan gratuito, comunes a todo el sistema y editables por el dueño. No pertenece a ningún tenant.
/// `SinLimite` (999999) es el valor inicial.
/// </summary>
public sealed class LimitesPlan
{
    public const int SinLimite = 999_999;

    public static readonly Guid IdUnico = new("00000000-0000-0000-0000-0000000000a1");

    public Guid Id { get; private set; } = IdUnico;

    public int PrestamosActivos { get; private set; } = SinLimite;

    public int Contratos { get; private set; } = SinLimite;

    public int ExportacionesMes { get; private set; } = SinLimite;

    public int DiasResumen { get; private set; } = SinLimite;

    public int Cobradores { get; private set; } = SinLimite;

    public void Cambiar(int prestamosActivos, int contratos, int exportacionesMes, int diasResumen, int cobradores)
    {
        if (new[] { prestamosActivos, contratos, exportacionesMes, diasResumen, cobradores }.Any(v => v is < 0 or > SinLimite))
        {
            throw new DomainException("limite_invalido", "Los límites van de 0 a 999999.");
        }

        (PrestamosActivos, Contratos, ExportacionesMes, DiasResumen, Cobradores) =
            (prestamosActivos, contratos, exportacionesMes, diasResumen, cobradores);
    }
}
