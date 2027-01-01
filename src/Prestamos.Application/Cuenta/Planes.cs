using Prestamos.Application.Mediator;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Cuenta;

public enum RecursoPlan
{
    PrestamoActivo,
    Contrato,
    Exportacion,
    Cobrador,
}

/// <summary>Topes del plan. Solo limitan lo nuevo: consultar, cobrar y descargar siempre se puede.</summary>
public interface IControlPlan
{
    /// <summary>409 `plan_limite` si el negocio ya llegó al tope.</summary>
    Task ExigirAsync(RecursoPlan recurso, CancellationToken ct);

    Task<MiPlanDto> MiPlanAsync(CancellationToken ct);
}

public sealed record LimitesDto(int PrestamosActivos, int Contratos, int ExportacionesMes, int DiasResumen, int Cobradores);

public sealed record UsoDto(int PrestamosActivos, int Contratos, int ExportacionesMes, int Cobradores);

public sealed record MiPlanDto(TipoPlan Plan, DateOnly? Hasta, LimitesDto Limites, UsoDto Uso);

public sealed record MiPlanQuery : IRequest<MiPlanDto>;

// ---------- Panel del dueño ----------

public sealed record CuentaResumenDto(
    Guid Id, string Negocio, string Propietario, string Correo, DateTimeOffset CreadoEn, DateTimeOffset? UltimoIngresoEn,
    string Plan, DateOnly? PlanHasta, int Clientes, int Prestamos, int PrestamosActivos, int Contratos, int Exportaciones);

public sealed record PanelDto(IReadOnlyList<CuentaResumenDto> Cuentas, LimitesDto Limites);

public interface IServicioDueno
{
    /// <summary>true solo para el correo configurado en `Owner:Email`, ya verificado.</summary>
    Task<bool> EsDuenoAsync(Guid usuarioId, CancellationToken ct);

    /// <summary>Cantidades por cuenta. Nunca datos de los clientes de cada negocio.</summary>
    Task<PanelDto> PanelAsync(CancellationToken ct);

    Task CambiarPlanAsync(Guid tenantId, TipoPlan plan, DateOnly? hasta, CancellationToken ct);

    Task CambiarLimitesAsync(LimitesDto limites, CancellationToken ct);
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
