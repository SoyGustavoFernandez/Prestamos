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

    /// <summary>Clientes activos.</summary>
    public int Clientes { get; private set; } = SinLimite;

    public decimal PrecioMensual { get; private set; } = 29;

    public decimal PrecioAnual { get; private set; } = 290;

    /// <summary>Número al que se paga por Yape; vacío si aún no se publica.</summary>
    public string Yape { get; private set; } = string.Empty;

    /// <summary>WhatsApp de contacto, normalizado a 51XXXXXXXXX; vacío si aún no se publica.</summary>
    public string Whatsapp { get; private set; } = string.Empty;

    public const int QrMaximo = 500 * 1024;

    /// <summary>Imagen del QR de cobro. Se sube desde el panel: no va en el repositorio.</summary>
    public byte[]? Qr { get; private set; }

    public string? QrTipo { get; private set; }

    /// <summary>null la quita. El tipo se decide por el contenido, no por lo que diga el navegador.</summary>
    public void CambiarQr(byte[]? imagen)
    {
        if (imagen is null || imagen.Length == 0)
        {
            (Qr, QrTipo) = (null, null);
            return;
        }

        var tipo = imagen switch
        {
            [0x89, 0x50, 0x4E, 0x47, ..] => "image/png",
            [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
            _ => null,
        };
        if (tipo is null || imagen.Length > QrMaximo)
        {
            throw new DomainException("qr_invalido", "Suba una imagen PNG o JPG de hasta 500 KB.");
        }

        (Qr, QrTipo) = (imagen, tipo);
    }

    public void CambiarPrecios(decimal mensual, decimal anual, string? yape, string? whatsapp)
    {
        if (mensual is <= 0 or > 100_000 || anual is <= 0 or > 100_000)
        {
            throw new DomainException("precio_invalido", "Los precios deben ser mayores que cero.");
        }

        (PrecioMensual, PrecioAnual, Yape, Whatsapp) = (mensual, anual, Celular(yape), Celular(whatsapp));
    }

    private static string Celular(string? texto) => string.IsNullOrWhiteSpace(texto)
        ? string.Empty
        : Domain.Clientes.Telefono.Normalizar(texto)
            ?? throw new DomainException("telefono_invalido", "Ingrese un celular de 9 dígitos que empiece en 9.");

    public void Cambiar(int prestamosActivos, int contratos, int exportacionesMes, int diasResumen, int cobradores, int clientes)
    {
        if (new[] { prestamosActivos, contratos, exportacionesMes, diasResumen, cobradores, clientes }.Any(v => v is < 0 or > SinLimite))
        {
            throw new DomainException("limite_invalido", "Los límites van de 0 a 999999.");
        }

        (PrestamosActivos, Contratos, ExportacionesMes, DiasResumen, Cobradores, Clientes) =
            (prestamosActivos, contratos, exportacionesMes, diasResumen, cobradores, clientes);
    }
}
