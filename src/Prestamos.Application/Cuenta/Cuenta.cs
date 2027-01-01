using Prestamos.Application.Mediator;

namespace Prestamos.Application.Cuenta;

/// <summary>Datos del negocio en curso: descarga y eliminación (solo el tenant autenticado).</summary>
public interface IServicioCuenta
{
    Task<object> ExportarAsync(CancellationToken ct);

    Task EliminarAsync(string confirmacion, CancellationToken ct);
}

public sealed record ExportarCuentaQuery : IRequest<object>;

/// <param name="Confirmacion">El nombre del negocio, escrito por el usuario.</param>
public sealed record EliminarCuentaCommand(string? Confirmacion) : IRequest<Unit>;

internal sealed class ExportarCuentaHandler(IServicioCuenta cuenta) : IRequestHandler<ExportarCuentaQuery, object>
{
    public Task<object> Handle(ExportarCuentaQuery request, CancellationToken ct) => cuenta.ExportarAsync(ct);
}

internal sealed class EliminarCuentaHandler(IServicioCuenta cuenta) : IRequestHandler<EliminarCuentaCommand, Unit>
{
    public async Task<Unit> Handle(EliminarCuentaCommand request, CancellationToken ct)
    {
        await cuenta.EliminarAsync(request.Confirmacion ?? string.Empty, ct);
        return default;
    }
}
