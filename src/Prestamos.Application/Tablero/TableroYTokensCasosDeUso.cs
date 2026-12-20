using System.Security.Cryptography;
using FluentValidation;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Tablero;

public sealed record ObtenerTableroQuery : IRequest<TableroDto>;

public sealed record ObtenerResumenDiarioQuery(int? Dias) : IRequest<ResumenDiarioDto>;

public sealed record ListarTokensQuery : IRequest<IReadOnlyList<TokenApiDto>>;

public sealed record CrearTokenCommand(string Nombre) : IRequest<TokenApiCreadoDto>;

public sealed record RevocarTokenCommand(Guid Id) : IRequest<Unit>;

public static class TokensApi
{
    public const string Prefijo = "pst_";

    public static (string Token, string Prefijo, string Hash) Generar()
    {
        var token = Prefijo + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        return (token, token[..12], Util.Hash(token));
    }

    public static string Hash(string token) => Util.Hash(token);
}

internal sealed class ResumenDiarioValidator : AbstractValidator<ObtenerResumenDiarioQuery>
{
    public ResumenDiarioValidator() =>
        RuleFor(x => x.Dias).InclusiveBetween(0, 30).When(x => x.Dias is not null).WithMessage("Debe estar entre 0 y 30.");
}

internal sealed class CrearTokenValidator : AbstractValidator<CrearTokenCommand>
{
    public CrearTokenValidator() =>
        RuleFor(x => x.Nombre).NotEmpty().WithMessage("Ingrese un nombre.")
            .MaximumLength(100).WithMessage("Máximo 100 caracteres.");
}

internal sealed class ObtenerTableroHandler(ContextoNegocio contexto, IConsultas consultas)
    : IRequestHandler<ObtenerTableroQuery, TableroDto>
{
    public async Task<TableroDto> Handle(ObtenerTableroQuery request, CancellationToken ct) =>
        await consultas.TableroAsync(await contexto.HoyAsync(ct), 7, ct);
}

internal sealed class ObtenerResumenDiarioHandler(ContextoNegocio contexto, IConsultas consultas)
    : IRequestHandler<ObtenerResumenDiarioQuery, ResumenDiarioDto>
{
    public async Task<ResumenDiarioDto> Handle(ObtenerResumenDiarioQuery request, CancellationToken ct)
    {
        var config = await contexto.ConfiguracionAsync(ct);
        var hoy = await contexto.HoyAsync(ct);
        var tablero = await consultas.TableroAsync(hoy, request.Dias ?? 3, ct);
        var activos = await consultas.PrestamosActivosAsync(hoy, ct);
        return new ResumenDiarioDto(hoy, config.ZonaHoraria, tablero.Totales, tablero.Vencidos, tablero.Hoy, tablero.Proximos, activos);
    }
}

internal static class TokenMapeo
{
    public static TokenApiDto ADto(this TokenApi t) => new(t.Id, t.Nombre, t.Prefijo, t.CreadoEn, t.UltimoUsoEn, t.RevocadoEn);
}

internal sealed class ListarTokensHandler(IConfiguracionRepositorio repo)
    : IRequestHandler<ListarTokensQuery, IReadOnlyList<TokenApiDto>>
{
    public async Task<IReadOnlyList<TokenApiDto>> Handle(ListarTokensQuery request, CancellationToken ct) =>
        [.. (await repo.TokensAsync(ct)).OrderByDescending(t => t.CreadoEn).Select(t => t.ADto())];
}

internal sealed class CrearTokenHandler(IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<CrearTokenCommand, TokenApiCreadoDto>
{
    public async Task<TokenApiCreadoDto> Handle(CrearTokenCommand request, CancellationToken ct)
    {
        var (token, prefijo, hash) = TokensApi.Generar();
        var entidad = new TokenApi(request.Nombre, prefijo, hash);
        repo.AgregarToken(entidad);
        auditoria.Registrar("TokenApiCreado", "TokenApi", entidad.Id, new { entidad.Nombre, prefijo });
        await uow.GuardarCambiosAsync(ct);
        var dto = entidad.ADto();
        return new TokenApiCreadoDto(dto.Id, dto.Nombre, dto.Prefijo, dto.CreadoEn, dto.UltimoUsoEn, dto.RevocadoEn, token);
    }
}

internal sealed class RevocarTokenHandler(ContextoNegocio contexto, IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<RevocarTokenCommand, Unit>
{
    public async Task<Unit> Handle(RevocarTokenCommand request, CancellationToken ct)
    {
        var token = await repo.ObtenerTokenAsync(request.Id, ct) ?? throw ApplicationError.NoEncontrado();
        token.Revocar(contexto.Ahora);
        auditoria.Registrar("TokenApiRevocado", "TokenApi", token.Id, new { token.Nombre });
        await uow.GuardarCambiosAsync(ct);
        return default;
    }
}
