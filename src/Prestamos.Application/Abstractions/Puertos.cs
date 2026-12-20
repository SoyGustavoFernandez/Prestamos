using Prestamos.Application.Dtos;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Abstractions;

/// <summary>Otra operación modificó el mismo préstamo (rowversion), o hubo un interbloqueo.</summary>
public sealed class ConcurrenciaException() : Exception("Los datos cambiaron mientras los editaba.");

/// <summary>Índice único violado al guardar (DNI, clave de idempotencia, código).</summary>
public sealed class ViolacionUnicaException() : Exception("Ya existe un registro con esos datos.");

public interface IPrestamosRepositorio
{
    /// <summary>Agregado completo (cuotas, pagos con aplicaciones, eventos y contrato), con seguimiento.</summary>
    Task<Prestamo?> ObtenerAsync(Guid id, CancellationToken ct);

    void Agregar(Prestamo prestamo);

    Task<Pago?> BuscarPagoPorClaveAsync(Guid claveIdempotencia, CancellationToken ct);

    /// <summary>Correlativo atómico por tenant: `P-000123`.</summary>
    Task<string> SiguienteCodigoAsync(CancellationToken ct);
}

public interface IClientesRepositorio
{
    Task<Cliente?> ObtenerAsync(Guid id, CancellationToken ct);

    void Agregar(Cliente cliente);

    Task<bool> ExisteDniAsync(string dni, Guid? excluirId, CancellationToken ct);
}

public interface IConfiguracionRepositorio
{
    /// <summary>Si el tenant aún no tiene configuración (alta anterior), la crea con valores por defecto.</summary>
    Task<ConfiguracionTenant> ObtenerAsync(CancellationToken ct);

    Task<Tenant> ObtenerTenantAsync(CancellationToken ct);

    Task<IReadOnlyList<PlantillaMensaje>> PlantillasMensajeAsync(CancellationToken ct);

    Task<PlantillaContrato> PlantillaContratoActivaAsync(CancellationToken ct);

    Task<IReadOnlyList<PlantillaContrato>> VersionesContratoAsync(CancellationToken ct);

    void AgregarPlantillaContrato(PlantillaContrato plantilla);

    Task<IReadOnlyList<TokenApi>> TokensAsync(CancellationToken ct);

    Task<TokenApi?> ObtenerTokenAsync(Guid id, CancellationToken ct);

    void AgregarToken(TokenApi token);
}

public interface IAuditoria
{
    /// <summary>RN-14. Se guarda junto con el resto de cambios; no incluir datos personales.</summary>
    void Registrar(string accion, string entidad, Guid entidadId, object? datos = null);
}

public sealed record FiltroPrestamos(
    IReadOnlyList<EstadoPrestamo> Estados,
    Guid? ClienteId,
    Modalidad? Modalidad,
    bool? Atrasado,
    string? Codigo,
    int Page,
    int PageSize);

/// <summary>Lecturas optimizadas (proyecciones directas, sin cargar agregados).</summary>
public interface IConsultas
{
    Task<Paginado<ClienteResumenDto>> BuscarClientesAsync(string? texto, bool? activo, int page, int pageSize, DateOnly hoy, CancellationToken ct);

    Task<IReadOnlyList<PrestamoResumenDto>> PrestamosDeClienteAsync(Guid clienteId, DateOnly hoy, CancellationToken ct);

    Task<decimal> CapitalPendienteDeClienteAsync(Guid clienteId, CancellationToken ct);

    Task<Paginado<PrestamoResumenDto>> ListarPrestamosAsync(FiltroPrestamos filtro, DateOnly hoy, CancellationToken ct);

    Task<TableroDto> TableroAsync(DateOnly hoy, int diasProximos, CancellationToken ct);

    Task<IReadOnlyList<PrestamoActivoDto>> PrestamosActivosAsync(DateOnly hoy, CancellationToken ct);
}

/// <summary>Una fila del cronograma impreso en el contrato.</summary>
public sealed record FilaCronograma(int Numero, string Fecha, string Monto, string Capital, string Interes);

public interface IGeneradorPdf
{
    /// <summary>Renderiza el Markdown restringido de RN-11 con los valores dados.</summary>
    byte[] GenerarContrato(string markdown, IReadOnlyDictionary<string, string> valores, IReadOnlyList<FilaCronograma> cronograma);
}
