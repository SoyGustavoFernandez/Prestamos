using FluentValidation;
using Prestamos.Application.Common;
using Prestamos.Application.Mediator;

namespace Prestamos.Application.Cuenta;

// ---------- Reportes ----------

public sealed record MesReporteDto(int Anio, int Mes, decimal Prestado, decimal Cobrado, decimal InteresCobrado);

/// <param name="Anios">Años con movimientos, el más reciente primero; siempre incluye el actual.</param>
public sealed record ReporteAnualDto(int Anio, IReadOnlyList<int> Anios, IReadOnlyList<MesReporteDto> Meses);

public interface IServicioReportes
{
    /// <summary>Los meses del año pedido; del año en curso, solo hasta `hoy` (fecha del negocio).</summary>
    Task<ReporteAnualDto> AnualAsync(int? anio, DateOnly hoy, CancellationToken ct);

    Task<byte[]> ExcelAsync(int? anio, DateOnly hoy, CancellationToken ct);
}

public sealed record ReporteAnualQuery(int? Anio) : IRequest<ReporteAnualDto>;

public sealed record ExportarExcelCommand(int? Anio) : IRequest<byte[]>;

// ---------- Resumen diario por correo ----------

/// <param name="Disponible">false si el ambiente no envía correos.</param>
/// <param name="DiasRestantes">Días de prueba que quedan en el plan gratuito; null sin límite.</param>
public sealed record ResumenCorreoDto(bool Activo, bool Disponible, int? DiasRestantes);

public interface IServicioResumen
{
    Task<ResumenCorreoDto> EstadoAsync(CancellationToken ct);

    Task CambiarAsync(bool activo, CancellationToken ct);
}

public sealed record ResumenCorreoQuery : IRequest<ResumenCorreoDto>;

public sealed record CambiarResumenCorreoCommand(bool Activo) : IRequest<Unit>;

// ---------- Cobradores ----------

public sealed record CobradorDto(Guid Id, string Nombre, string Correo, bool Activo, int Clientes);

public interface IServicioCobradores
{
    Task<IReadOnlyList<CobradorDto>> ListarAsync(CancellationToken ct);

    Task CrearAsync(string nombre, string correo, CancellationToken ct);

    Task CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct);

    Task<Guid?> DeClienteAsync(Guid clienteId, CancellationToken ct);

    Task AsignarAsync(Guid clienteId, Guid? cobradorId, CancellationToken ct);
}

public sealed record CobradoresQuery : IRequest<IReadOnlyList<CobradorDto>>;

public sealed record CrearCobradorCommand(string Nombre, string Correo) : IRequest<Unit>;

public sealed record CambiarEstadoCobradorCommand(Guid Id, bool Activo) : IRequest<Unit>;

public sealed record CobradorDeClienteQuery(Guid ClienteId) : IRequest<CobradorAsignadoDto>;

public sealed record CobradorAsignadoDto(Guid? CobradorId);

public sealed record AsignarCobradorCommand(Guid ClienteId, Guid? CobradorId) : IRequest<Unit>;

internal sealed class CrearCobradorValidator : AbstractValidator<CrearCobradorCommand>
{
    public CrearCobradorValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().WithMessage("Ingrese el nombre.").Length(2, 100).WithMessage("Debe tener entre 2 y 100 caracteres.");
        RuleFor(x => x.Correo).NotEmpty().WithMessage("Ingrese el correo.").EmailAddress().WithMessage("Correo no válido.").MaximumLength(256);
    }
}

internal sealed class ReporteAnualHandler(IServicioReportes r, ContextoNegocio contexto)
    : IRequestHandler<ReporteAnualQuery, ReporteAnualDto>
{
    public async Task<ReporteAnualDto> Handle(ReporteAnualQuery request, CancellationToken ct) =>
        await r.AnualAsync(request.Anio, await contexto.HoyAsync(ct), ct);
}

internal sealed class ExportarExcelHandler(IServicioReportes r, ContextoNegocio contexto) : IRequestHandler<ExportarExcelCommand, byte[]>
{
    public async Task<byte[]> Handle(ExportarExcelCommand request, CancellationToken ct) =>
        await r.ExcelAsync(request.Anio, await contexto.HoyAsync(ct), ct);
}

internal sealed class ResumenCorreoHandler(IServicioResumen r) : IRequestHandler<ResumenCorreoQuery, ResumenCorreoDto>
{
    public Task<ResumenCorreoDto> Handle(ResumenCorreoQuery request, CancellationToken ct) => r.EstadoAsync(ct);
}

internal sealed class CambiarResumenCorreoHandler(IServicioResumen r) : IRequestHandler<CambiarResumenCorreoCommand, Unit>
{
    public async Task<Unit> Handle(CambiarResumenCorreoCommand request, CancellationToken ct)
    {
        await r.CambiarAsync(request.Activo, ct);
        return default;
    }
}

internal sealed class CobradoresHandler(IServicioCobradores c) : IRequestHandler<CobradoresQuery, IReadOnlyList<CobradorDto>>
{
    public Task<IReadOnlyList<CobradorDto>> Handle(CobradoresQuery request, CancellationToken ct) => c.ListarAsync(ct);
}

internal sealed class CrearCobradorHandler(IServicioCobradores c) : IRequestHandler<CrearCobradorCommand, Unit>
{
    public async Task<Unit> Handle(CrearCobradorCommand request, CancellationToken ct)
    {
        await c.CrearAsync(request.Nombre.Trim(), request.Correo.Trim(), ct);
        return default;
    }
}

internal sealed class CambiarEstadoCobradorHandler(IServicioCobradores c) : IRequestHandler<CambiarEstadoCobradorCommand, Unit>
{
    public async Task<Unit> Handle(CambiarEstadoCobradorCommand request, CancellationToken ct)
    {
        await c.CambiarEstadoAsync(request.Id, request.Activo, ct);
        return default;
    }
}

internal sealed class CobradorDeClienteHandler(IServicioCobradores c) : IRequestHandler<CobradorDeClienteQuery, CobradorAsignadoDto>
{
    public async Task<CobradorAsignadoDto> Handle(CobradorDeClienteQuery request, CancellationToken ct) =>
        new(await c.DeClienteAsync(request.ClienteId, ct));
}

internal sealed class AsignarCobradorHandler(IServicioCobradores c) : IRequestHandler<AsignarCobradorCommand, Unit>
{
    public async Task<Unit> Handle(AsignarCobradorCommand request, CancellationToken ct)
    {
        await c.AsignarAsync(request.ClienteId, request.CobradorId, ct);
        return default;
    }
}
