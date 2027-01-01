using Prestamos.Application.Cuenta;
using Prestamos.Application.Mediator;

namespace Prestamos.Api.Endpoints;

internal sealed class CuentaEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder api)
    {
        var cuenta = api.MapGroup("/cuenta").WithTags("Cuenta");
        cuenta.MapGet("/exportar", async (ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new ExportarCuentaQuery(), ct)));
        cuenta.MapPost("/eliminar", async (EliminarCuentaCommand command, ISender s, CancellationToken ct) =>
        {
            await s.Send(command, ct);
            return Results.NoContent();
        });
    }
}
