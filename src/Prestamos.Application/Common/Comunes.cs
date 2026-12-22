using System.Security.Cryptography;
using System.Text;
using Prestamos.Application.Abstractions;
using Prestamos.Domain.Common;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Common;

/// <summary>Configuración del tenant y "hoy" en su zona horaria, resueltos una vez por petición.</summary>
public sealed class ContextoNegocio(IConfiguracionRepositorio configuraciones, TimeProvider reloj)
{
    private ConfiguracionTenant? _configuracion;

    public TimeProvider Reloj => reloj;

    public DateTimeOffset Ahora => reloj.GetUtcNow();

    public async Task<ConfiguracionTenant> ConfiguracionAsync(CancellationToken ct) =>
        _configuracion ??= await configuraciones.ObtenerAsync(ct);

    public async Task<DateOnly> HoyAsync(CancellationToken ct) =>
        reloj.HoyEn((await ConfiguracionAsync(ct)).ZonaHoraria);
}

public static class Util
{
    public const int PaginaMaxima = 100;

    /// <summary>Tope de `page`: evita que el desplazamiento (page-1)*pageSize desborde.</summary>
    public const int PaginaNumeroMaximo = 1_000_000;

    /// <summary>Versión opaca para el cliente (rowversion en base64).</summary>
    public static string Version(byte[] rowVersion) => Convert.ToBase64String(rowVersion);

    public static string Hash(string texto) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));

    /// <summary>Huella de los datos de una operación, para detectar la misma clave con datos distintos.</summary>
    public static string Huella(params object?[] partes) =>
        Hash(string.Join('|', partes.Select(p => p switch
        {
            null => string.Empty,
            DateOnly d => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            decimal m => m.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            _ => p.ToString(),
        })));

    public static ApplicationError Concurrencia() =>
        ApplicationError.Conflicto("concurrencia", "Los datos cambiaron mientras los editaba. Recargue e intente de nuevo.");

    public static ApplicationError IdempotenciaConflicto() =>
        ApplicationError.Conflicto("idempotencia_conflicto", "La clave de idempotencia ya se usó con otros datos.");

    /// <summary>Todo cambio sobre un préstamo existente exige la versión que el cliente leyó.</summary>
    public static void ExigirVersion(Domain.Prestamos.Prestamo prestamo, string? version)
    {
        if (version is null || version != Version(prestamo.RowVersion))
        {
            throw Concurrencia();
        }
    }
}
