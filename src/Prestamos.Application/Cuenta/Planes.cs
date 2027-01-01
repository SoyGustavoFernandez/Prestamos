using Prestamos.Application.Common;
using Prestamos.Application.Mediator;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Cuenta;

public enum RecursoPlan
{
    PrestamoActivo,
    Contrato,
    Exportacion,
    Cobrador,
    Cliente,
}

/// <summary>Topes del plan. Solo limitan lo nuevo: consultar, cobrar y descargar siempre se puede.</summary>
public interface IControlPlan
{
    /// <summary>409 `plan_limite` si el negocio ya llegó al tope.</summary>
    Task ExigirAsync(RecursoPlan recurso, CancellationToken ct);

    Task<MiPlanDto> MiPlanAsync(CancellationToken ct);
}

public sealed record LimitesDto(int PrestamosActivos, int Contratos, int ExportacionesMes, int DiasResumen, int Cobradores, int Clientes = LimitesPlan.SinLimite);

public sealed record UsoDto(int PrestamosActivos, int Contratos, int ExportacionesMes, int Cobradores, int Clientes);

public sealed record MiPlanDto(TipoPlan Plan, DateOnly? Hasta, LimitesDto Limites, UsoDto Uso);

public sealed record MiPlanQuery : IRequest<MiPlanDto>;

// ---------- Panel del dueño ----------

public sealed record CuentaResumenDto(
    Guid Id, string Negocio, string Propietario, string Correo, DateTimeOffset CreadoEn, DateTimeOffset? UltimoIngresoEn,
    string Plan, DateOnly? PlanHasta, int Clientes, int Prestamos, int PrestamosActivos, int Contratos, int Exportaciones);

public sealed record PreciosDto(decimal PrecioMensual, decimal PrecioAnual, string? Yape, string? Whatsapp);

/// <summary>Lo que ve un negocio en la pantalla «Planes».</summary>
/// <param name="Qr">Imagen del QR de cobro como `data:`; null si no se subió.</param>
public sealed record PlanesDto(PreciosDto Precios, LimitesDto Limites, string? Qr = null);

/// <param name="Imagen">PNG o JPG en base64; null quita el QR.</param>
public sealed record CambiarQrCommand(string? Imagen) : IRequest<Unit>;

public sealed record PlanesQuery : IRequest<PlanesDto>;

public sealed record CambiarPreciosCommand(PreciosDto Precios) : IRequest<Unit>;

public sealed record PanelDto(IReadOnlyList<CuentaResumenDto> Cuentas, LimitesDto Limites, PreciosDto Precios);

public interface IServicioDueno
{
    /// <summary>true solo para el correo configurado en `Owner:Email`, ya verificado.</summary>
    Task<bool> EsDuenoAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Cantidades por cuenta. Nunca datos de los clientes de cada negocio.</summary>
    Task<PanelDto> PanelAsync(CancellationToken ct);

    Task CambiarPlanAsync(Guid tenantId, TipoPlan plan, DateOnly? hasta, CancellationToken ct);

    Task CambiarLimitesAsync(LimitesDto limites, CancellationToken ct);

    Task<PlanesDto> PlanesAsync(CancellationToken ct);

    Task CambiarPreciosAsync(PreciosDto precios, CancellationToken ct);

    Task CambiarQrAsync(byte[]? imagen, CancellationToken ct);
}

public sealed record PanelQuery : IRequest<PanelDto>;

public sealed record CambiarPlanCommand(Guid TenantId, TipoPlan Plan, DateOnly? Hasta) : IRequest<Unit>;

public sealed record CambiarLimitesCommand(LimitesDto Limites) : IRequest<Unit>;

internal sealed class MiPlanHandler(IControlPlan plan) : IRequestHandler<MiPlanQuery, MiPlanDto>
{
    public Task<MiPlanDto> Handle(MiPlanQuery request, CancellationToken ct) => plan.MiPlanAsync(ct);
}

internal sealed class PanelHandler(IServicioDueno dueno) : IRequestHandler<PanelQuery, PanelDto>
{
    public Task<PanelDto> Handle(PanelQuery request, CancellationToken ct) => dueno.PanelAsync(ct);
}

internal sealed class CambiarPlanHandler(IServicioDueno dueno) : IRequestHandler<CambiarPlanCommand, Unit>
{
    public async Task<Unit> Handle(CambiarPlanCommand request, CancellationToken ct)
    {
        await dueno.CambiarPlanAsync(request.TenantId, request.Plan, request.Hasta, ct);
        return default;
    }
}

internal sealed class CambiarLimitesHandler(IServicioDueno dueno) : IRequestHandler<CambiarLimitesCommand, Unit>
{
    public async Task<Unit> Handle(CambiarLimitesCommand request, CancellationToken ct)
    {
        await dueno.CambiarLimitesAsync(request.Limites, ct);
        return default;
    }
}
internal sealed class PlanesHandler(IServicioDueno dueno) : IRequestHandler<PlanesQuery, PlanesDto>
{
    public Task<PlanesDto> Handle(PlanesQuery request, CancellationToken ct) => dueno.PlanesAsync(ct);
}

internal sealed class CambiarPreciosHandler(IServicioDueno dueno) : IRequestHandler<CambiarPreciosCommand, Unit>
{
    public async Task<Unit> Handle(CambiarPreciosCommand request, CancellationToken ct)
    {
        await dueno.CambiarPreciosAsync(request.Precios, ct);
        return default;
    }
}
internal sealed class CambiarQrHandler(IServicioDueno dueno) : IRequestHandler<CambiarQrCommand, Unit>
{
    public async Task<Unit> Handle(CambiarQrCommand request, CancellationToken ct)
    {
        byte[]? imagen = null;
        if (!string.IsNullOrEmpty(request.Imagen))
        {
            var bytes = new byte[request.Imagen.Length];
            if (!Convert.TryFromBase64String(request.Imagen, bytes, out var largo))
            {
                throw ApplicationError.Conflicto("qr_invalido", "No se pudo leer la imagen.");
            }

            imagen = bytes[..largo];
        }

        await dueno.CambiarQrAsync(imagen, ct);
        return default;
    }
}
