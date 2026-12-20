using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Prestamos.Application.Abstractions;
using Prestamos.Infrastructure.Identity;

namespace Prestamos.Api.Infrastructure;

/// <summary>
/// Esquema propio para `GET /resumen-diario`: solo acepta tokens `pst_…` (no el JWT) y esos tokens no sirven en ningún
/// otro endpoint porque el esquema por defecto es JWT.
/// </summary>
internal static class TokenApiAuthentication
{
    public const string Esquema = "TokenApi";
    public const string Politica = "ResumenDiario";
}

internal sealed class TokenApiHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    TokensApiServicio tokens,
    ITenantActual tenant) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var cabecera = Request.Headers.Authorization.ToString();
        if (!cabecera.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var validado = await tokens.ValidarAsync(cabecera["Bearer ".Length..].Trim(), Context.RequestAborted);
        if (validado is null)
        {
            return AuthenticateResult.Fail("Token no válido.");
        }

        tenant.Establecer(validado.TenantId, null);
        var identidad = new ClaimsIdentity(
            [new Claim(Claims.TenantId, validado.TenantId.ToString()), new Claim("token_id", validado.TokenId.ToString())],
            TokenApiAuthentication.Esquema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identidad), TokenApiAuthentication.Esquema));
    }
}
