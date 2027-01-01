using System.Security.Claims;
using Prestamos.Application.Cuenta;
using Prestamos.Application.Mediator;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Identity;

namespace Prestamos.Api.Endpoints;

internal sealed class PlanEndpoints : IEndpointModule
{
    private sealed record PlanBody(TipoPlan Plan, DateOnly? Hasta);

    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/plan", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new MiPlanQuery(), ct)))
            .WithTags("Plan").Produces<MiPlanDto>();
        api.MapGet("/planes", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new PlanesQuery(), ct)))
            .WithTags("Plan").Produces<PlanesDto>();

        var dueno = api.MapGroup("/dueno").WithTags("Dueño");
        // Para cualquier otra cuenta estas rutas no existen.
        dueno.AddEndpointFilter(async (contexto, siguiente) =>
        {
            var servicio = contexto.HttpContext.RequestServices.GetRequiredService<IServicioDueno>();
            return Guid.TryParse(contexto.HttpContext.User.FindFirstValue(Claims.UsuarioId), out var id)
                && await servicio.EsDuenoAsync(id, contexto.HttpContext.RequestAborted)
                    ? await siguiente(contexto)
                    : Results.NotFound();
        });
        dueno.MapGet("/panel", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new PanelQuery(), ct)))
            .Produces<PanelDto>();
        dueno.MapPut("/cuentas/{id:guid}/plan", async (Guid id, PlanBody b, ISender s, CancellationToken ct) =>
        {
            await s.Send(new CambiarPlanCommand(id, b.Plan, b.Hasta), ct);
            return Results.NoContent();
        });
        dueno.MapPut("/precios", async (PreciosDto precios, ISender s, CancellationToken ct) =>
        {
            await s.Send(new CambiarPreciosCommand(precios), ct);
            return Results.NoContent();
        });
        dueno.MapPut("/qr", async (CambiarQrCommand command, ISender s, CancellationToken ct) =>
        {
            await s.Send(command, ct);
            return Results.NoContent();
        });
        dueno.MapPut("/limites", async (LimitesDto limites, ISender s, CancellationToken ct) =>
        {
            await s.Send(new CambiarLimitesCommand(limites), ct);
            return Results.NoContent();
        });
    }
}
