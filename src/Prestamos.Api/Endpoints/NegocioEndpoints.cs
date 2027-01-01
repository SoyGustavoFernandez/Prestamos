using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Prestamos.Api.Infrastructure;
using Prestamos.Application.Clientes;
using Prestamos.Application.Configuracion;
using Prestamos.Application.Contratos;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Application.Pagos;
using Prestamos.Application.Prestamos;
using Prestamos.Application.Tablero;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Api.Endpoints;

internal static class Peticion
{
    /// <summary>Enum estricto (sin números) desde la query; un valor desconocido es 400.</summary>
    public static T? Enumerado<T>(string? texto, string campo)
        where T : struct, Enum
    {
        if (string.IsNullOrEmpty(texto))
        {
            return null;
        }

        return Enum.TryParse<T>(texto, out var valor) && Enum.IsDefined(valor) && !char.IsDigit(texto[0])
            ? valor
            : throw new ValidationException([new FluentValidation.Results.ValidationFailure(campo, "Valor no válido.")]);
    }

    public static IResult Creado<T>(Resultado<T> r, string ubicacion) =>
        r.EsReintento ? Results.Ok(r.Valor) : Results.Created(ubicacion, r.Valor);
}

internal sealed class ConfiguracionEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/configuracion", async (ISender s, CancellationToken ct) =>
                Results.Ok(await s.Send(new ObtenerConfiguracionQuery(), ct)))
            .WithTags("Configuración").Produces<ConfiguracionDto>();
        api.MapPut("/configuracion", async (ConfiguracionDto body, ISender s, CancellationToken ct) =>
                Results.Ok(await s.Send(new ActualizarConfiguracionCommand(body), ct)))
            .WithTags("Configuración").Produces<ConfiguracionDto>();

        var plantillas = api.MapGroup("/plantillas-mensaje").WithTags("Configuración");
        plantillas.MapGet("", async (ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new ListarPlantillasMensajeQuery(), ct)));
        plantillas.MapPut("/{tipo}", async (string tipo, CambiarPlantillaBody body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new CambiarPlantillaMensajeCommand(Tipo(tipo), body.Contenido), ct)));
        plantillas.MapPost("/{tipo}/restaurar", async (string tipo, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new RestaurarPlantillaMensajeCommand(Tipo(tipo)), ct)));
    }

    private static TipoMensaje Tipo(string texto) => Peticion.Enumerado<TipoMensaje>(texto, "tipo")!.Value;

    private sealed record CambiarPlantillaBody(string Contenido);
}

internal sealed class ClientesEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/clientes").WithTags("Clientes");
        g.MapPost("/buscar", async (BuscarBody? body, ISender s, CancellationToken ct) =>
                Results.Ok(await s.Send(new BuscarClientesQuery(body?.Texto, body?.Activo, body?.Page, body?.PageSize), ct)))
            .Produces<Paginado<ClienteResumenDto>>();
        g.MapPost("", async (ClienteInput body, ISender s, CancellationToken ct) =>
        {
            var cliente = await s.Send(new CrearClienteCommand(body), ct);
            return Results.Created($"/api/v1/clientes/{cliente.Id}", cliente);
        }).Produces<ClienteDto>(201);
        g.MapGet("/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new ObtenerClienteQuery(id), ct))).Produces<ClienteDetalleDto>();
        g.MapPut("/{id:guid}", async (Guid id, ClienteInput body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new ActualizarClienteCommand(id, body), ct))).Produces<ClienteDto>();
        g.MapPost("/{id:guid}/desactivar", async (Guid id, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new CambiarEstadoClienteCommand(id, false), ct))).Produces<ClienteDto>();
        g.MapPost("/{id:guid}/activar", async (Guid id, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new CambiarEstadoClienteCommand(id, true), ct))).Produces<ClienteDto>();
    }

    private sealed record BuscarBody(string? Texto, bool? Activo, int? Page, int? PageSize);
}

internal sealed class PrestamosEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/prestamos").WithTags("Préstamos");

        g.MapPost("/vista-previa", async (VistaPreviaCronogramaQuery body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(body, ct))).Produces<CronogramaPreviewDto>();
        g.MapPost("", async (CrearPrestamoCommand body, ISender s, CancellationToken ct) =>
        {
            var prestamo = await s.Send(body, ct);
            return Results.Created($"/api/v1/prestamos/{prestamo.Id}", prestamo);
        }).Produces<PrestamoDetalleDto>(201);
        g.MapGet("", async (string[]? estado, Guid? clienteId, string? modalidad, bool? atrasado, string? codigo, int? page, int? pageSize,
                ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new ListarPrestamosQuery(
                [.. (estado ?? []).Select(e => Peticion.Enumerado<EstadoPrestamo>(e, "estado")!.Value)],
                clienteId, Peticion.Enumerado<Modalidad>(modalidad, "modalidad"), atrasado, codigo, page, pageSize), ct)))
            .Produces<Paginado<PrestamoResumenDto>>();
        g.MapGet("/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new ObtenerPrestamoQuery(id), ct))).Produces<PrestamoDetalleDto>();
        g.MapPost("/{id:guid}/anular", async (Guid id, AnularBody body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new AnularPrestamoCommand(id, body.Motivo, body.Version), ct))).Produces<PrestamoDetalleDto>();

        // Pagos
        g.MapPost("/{id:guid}/pagos/vista-previa", async (Guid id, VistaPagoBody body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new VistaPreviaPagoQuery(id, body.Monto), ct))).Produces<PagoPreviewDto>();
        g.MapPost("/{id:guid}/pagos", async (Guid id, PagoBody b, ISender s, CancellationToken ct) =>
                Peticion.Creado(await s.Send(new RegistrarPagoCommand(id, b.IdempotencyKey, b.Version, b.Monto, b.FechaPago, b.Medio, b.Nota), ct),
                    $"/api/v1/prestamos/{id}"))
            .Produces<PagoYPrestamoDto>(201);
        g.MapPost("/{id:guid}/pagos/{pagoId:guid}/anular", async (Guid id, Guid pagoId, AnularBody body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new AnularPagoCommand(id, pagoId, body.Motivo, body.Version), ct))).Produces<PrestamoDetalleDto>();

        // Prórroga y renovación
        g.MapPost("/{id:guid}/prorroga/vista-previa", async (Guid id, VistaProrrogaBody? body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new VistaPreviaProrrogaQuery(id, body?.NuevaFechaVencimiento), ct))).Produces<ProrrogaPreviewDto>();
        g.MapPost("/{id:guid}/prorroga", async (Guid id, ProrrogaBody b, ISender s, CancellationToken ct) =>
                Peticion.Creado(await s.Send(new ProrrogarCommand(id, b.IdempotencyKey, b.Version, b.FechaPago, b.Medio, b.Nota, b.NuevaFechaVencimiento), ct),
                    $"/api/v1/prestamos/{id}"))
            .Produces<PagoYPrestamoDto>(201);
        g.MapPost("/{id:guid}/liquidacion/vista-previa", async (Guid id, VistaLiquidacionBody? body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new VistaPreviaLiquidacionQuery(id, body?.FechaPago, body?.CalculoInteres), ct))).Produces<LiquidacionPreviewDto>();
        g.MapPost("/{id:guid}/liquidacion", async (Guid id, LiquidacionBody b, ISender s, CancellationToken ct) =>
                Peticion.Creado(await s.Send(new LiquidarCommand(id, b.IdempotencyKey, b.Version, b.FechaPago, b.Medio, b.Nota, b.CalculoInteres), ct),
                    $"/api/v1/prestamos/{id}"))
            .Produces<PagoYPrestamoDto>(201);
        g.MapPost("/{id:guid}/renovacion/vista-previa", async (Guid id, VistaRenovacionBody body, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new VistaPreviaRenovacionQuery(id, body.Nuevo), ct))).Produces<RenovacionPreviewDto>();
        g.MapPost("/{id:guid}/renovacion", async (Guid id, RenovacionBody b, ISender s, CancellationToken ct) =>
                Peticion.Creado(await s.Send(new RenovarCommand(id, b.IdempotencyKey, b.Version, b.Nuevo), ct), $"/api/v1/prestamos/{id}"))
            .Produces<RenovacionDto>(201);

        // Cuotas
        g.MapPut("/{id:guid}/cuotas/{cuotaId:guid}/fecha", async (Guid id, Guid cuotaId, FechaBody b, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new CorregirFechaCommand(id, cuotaId, b.NuevaFecha, b.Motivo, b.Version), ct))).Produces<PrestamoDetalleDto>();
        g.MapPost("/{id:guid}/cuotas/{cuotaId:guid}/recordatorio", async (Guid id, Guid cuotaId, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new RecordatorioCommand(id, cuotaId), ct))).Produces<RecordatorioDto>();

        // Contrato
        g.MapPost("/{id:guid}/contrato/generar", async (Guid id, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new GenerarContratoCommand(id), ct))).Produces<ContratoDto>()
            .RequireRateLimiting(ApiSetup.RateLimitArchivos);
        g.MapGet("/{id:guid}/contrato/pdf", async (Guid id, ISender s, CancellationToken ct) =>
            Archivo(await s.Send(new DescargarContratoQuery(id, false), ct)));
        g.MapGet("/{id:guid}/contrato/firmado", async (Guid id, ISender s, CancellationToken ct) =>
            Archivo(await s.Send(new DescargarContratoQuery(id, true), ct)));
        g.MapPost("/{id:guid}/contrato/firmado", async (Guid id, HttpRequest request, ISender s, CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
            {
                throw Invalido("archivo", "Envíe el archivo como multipart/form-data.");
            }

            var form = await request.ReadFormAsync(ct);
            var archivo = form.Files["archivo"] ?? throw Invalido("archivo", "Adjunte el archivo.");
            if (archivo.Length > AdjuntarContratoFirmadoHandlerLimite)
            {
                throw new Application.Common.ApplicationError(
                    Application.Common.TipoError.DemasiadoGrande, "archivo_muy_grande", "El archivo supera los 10 MB.");
            }

            using var memoria = new MemoryStream((int)archivo.Length);
            await archivo.CopyToAsync(memoria, ct);
            return Results.Ok(await s.Send(new AdjuntarContratoFirmadoCommand(id, memoria.ToArray()), ct));
        }).DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(AdjuntarContratoFirmadoHandlerLimite + (1024 * 1024)))
            .Produces<ContratoDto>();
    }

    private const int AdjuntarContratoFirmadoHandlerLimite = 10 * 1024 * 1024;

    private static IResult Archivo(ArchivoDescarga a) => Results.File(a.Contenido, a.ContentType, a.NombreArchivo);

    private static ValidationException Invalido(string campo, string mensaje) =>
        new([new FluentValidation.Results.ValidationFailure(campo, mensaje)]);

    private sealed record AnularBody(string Motivo, string Version);

    private sealed record VistaPagoBody(decimal Monto);

    private sealed record PagoBody(Guid IdempotencyKey, string Version, decimal Monto, DateOnly FechaPago, MedioPago? Medio, string? Nota);

    private sealed record VistaProrrogaBody(DateOnly? NuevaFechaVencimiento);

    private sealed record ProrrogaBody(
        Guid IdempotencyKey, string Version, DateOnly FechaPago, MedioPago? Medio, string? Nota, DateOnly? NuevaFechaVencimiento);

    private sealed record VistaLiquidacionBody(DateOnly? FechaPago, CalculoInteres? CalculoInteres);

    private sealed record LiquidacionBody(
        Guid IdempotencyKey, string Version, DateOnly FechaPago, MedioPago? Medio, string? Nota, CalculoInteres? CalculoInteres);

    private sealed record VistaRenovacionBody(CondicionesInput Nuevo);

    private sealed record RenovacionBody(Guid IdempotencyKey, string Version, CondicionesInput Nuevo);

    private sealed record FechaBody(DateOnly NuevaFecha, string Motivo, string Version);
}

internal sealed class ContratosEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder api)
    {
        var g = api.MapGroup("/plantilla-contrato").WithTags("Contratos");
        g.MapGet("", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new ObtenerPlantillaContratoQuery(), ct)))
            .Produces<PlantillaContratoDto>();
        g.MapPut("", async (ContenidoBody b, ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new GuardarPlantillaContratoCommand(b.Contenido), ct))).Produces<PlantillaContratoDto>();
        g.MapGet("/versiones", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new ListarVersionesContratoQuery(), ct)))
            .Produces<IReadOnlyList<VersionPlantillaDto>>();
        g.MapPost("/restaurar", async (ISender s, CancellationToken ct) =>
            Results.Ok(await s.Send(new RestaurarPlantillaContratoCommand(), ct))).Produces<PlantillaContratoDto>();
        g.MapPost("/vista-previa", async (ContenidoBody b, ISender s, CancellationToken ct) =>
            Results.File(await s.Send(new VistaPreviaPlantillaContratoQuery(b.Contenido), ct), "application/pdf", "vista-previa-contrato.pdf"))
            .RequireRateLimiting(ApiSetup.RateLimitArchivos);
    }

    private sealed record ContenidoBody(string Contenido);
}

internal sealed class TableroEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder api)
    {
        api.MapGet("/tablero", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new ObtenerTableroQuery(), ct)))
            .WithTags("Tablero").Produces<TableroDto>();

        var tokens = api.MapGroup("/tokens-api").WithTags("API de resumen");
        tokens.MapGet("", async (ISender s, CancellationToken ct) => Results.Ok(await s.Send(new ListarTokensQuery(), ct)))
            .Produces<IReadOnlyList<TokenApiDto>>();
        tokens.MapPost("", async (TokenBody b, ISender s, CancellationToken ct) =>
        {
            var creado = await s.Send(new CrearTokenCommand(b.Nombre), ct);
            return Results.Created($"/api/v1/tokens-api/{creado.Id}", creado);
        }).Produces<TokenApiCreadoDto>(201);
        tokens.MapDelete("/{id:guid}", async (Guid id, ISender s, CancellationToken ct) =>
        {
            await s.Send(new RevocarTokenCommand(id), ct);
            return Results.NoContent();
        });

        api.MapGet("/resumen-diario", async (int? dias, ISender s, CancellationToken ct) =>
                Results.Ok(await s.Send(new ObtenerResumenDiarioQuery(dias), ct)))
            .WithTags("API de resumen")
            .RequireAuthorization(TokenApiAuthentication.Politica)
            .RequireRateLimiting(ApiSetup.RateLimitResumen)
            .Produces<ResumenDiarioDto>();
    }

    private sealed record TokenBody(string Nombre);
}
