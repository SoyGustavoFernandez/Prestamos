using Prestamos.Application.Cuenta;
using Prestamos.Application.Mediator;

namespace Prestamos.Api.Endpoints;

internal sealed class FuncionesEndpoints : IEndpointModule
{
    private sealed record ActivoBody(bool Activo);

    private sealed record CobradorBody(Guid? CobradorId);

    public void Map(IEndpointRouteBuilder api)
    {
        var reportes = api.MapGroup("/reportes").WithTags("Reportes");
        reportes.MapGet("/anual", async (int? anio, ISender s, CancellationToken ct) => Results.Ok(await s.Send(new ReporteAnualQuery(anio), ct)));
        reportes.MapPost("/excel", async (int? anio, ISender s, CancellationToken ct) => Results.File(
            await s.Send(new ExportarExcelCommand(anio), ct),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "prestamos.xlsx"))
            .RequireRateLimiting(ApiSetup.RateLimitArchivos);

        api.MapGet("/resumen-correo", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new ResumenCorreoQuery(), ct)))
            .WithTags("Resumen por correo");
        api.MapPut("/resumen-correo", async (ActivoBody b, ISender s, CancellationToken ct) =>
        {
            await s.Send(new CambiarResumenCorreoCommand(b.Activo), ct);
            return Results.NoContent();
        }).WithTags("Resumen por correo");

        var cobradores = api.MapGroup("/cobradores").WithTags("Cobradores");
        cobradores.MapGet("", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new CobradoresQuery(), ct)));
        cobradores.MapPost("", async (CrearCobradorCommand c, ISender s, CancellationToken ct) =>
        {
            await s.Send(c, ct);
            return Results.NoContent();
        });
        cobradores.MapPut("/{id:guid}", async (Guid id, ActivoBody b, ISender s, CancellationToken ct) =>
        {
            await s.Send(new CambiarEstadoCobradorCommand(id, b.Activo), ct);
            return Results.NoContent();
        });
        api.MapGet("/clientes/{id:guid}/cobrador", async (Guid id, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new CobradorDeClienteQuery(id), ct))).WithTags("Cobradores");
        api.MapPut("/clientes/{id:guid}/cobrador", async (Guid id, CobradorBody b, ISender s, CancellationToken ct) =>
        {
            await s.Send(new AsignarCobradorCommand(id, b.CobradorId), ct);
            return Results.NoContent();
        }).WithTags("Cobradores");
    }
}
