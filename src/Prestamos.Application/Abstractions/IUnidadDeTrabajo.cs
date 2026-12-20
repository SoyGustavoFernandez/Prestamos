namespace Prestamos.Application.Abstractions;

public interface IUnidadDeTrabajo
{
    Task<int> GuardarCambiosAsync(CancellationToken ct);
}
