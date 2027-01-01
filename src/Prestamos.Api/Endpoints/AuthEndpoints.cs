using System.Security.Claims;
using Prestamos.Application.Auth;
using Prestamos.Application.Mediator;
using Prestamos.Infrastructure.Identity;

namespace Prestamos.Api.Endpoints;

public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiraEn, UsuarioDto Usuario);

/// <summary>Lo que la pantalla de acceso necesita saber. El ID de cliente de Google es público.</summary>
public sealed record AccesoResponse(string? GoogleClientId, bool ConContrasena, bool Recuperacion);

/// <summary>La cuenta se creó y falta confirmar el correo.</summary>
public sealed record RegistroPendienteResponse(bool VerificacionPendiente);

internal sealed class AuthEndpoints(IConfiguration configuration) : IEndpointModule
{
    public const string Cookie = "prestamos_refresh";

    private const string Ruta = "/api/v1/auth";

    public void Map(IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("Auth");

        var conContrasena = configuration.GetValue("Auth:PasswordEnabled", true);

        auth.MapGet("/acceso", (IServicioRecuperacion recuperacion) =>
            {
                var clientId = configuration["Auth:Google:ClientId"];
                return Results.Ok(new AccesoResponse(
                    string.IsNullOrWhiteSpace(clientId) ? null : clientId,
                    conContrasena,
                    recuperacion.Disponible));
            })
            .Produces<AccesoResponse>()
            .AllowAnonymous();

        auth.MapPost("/google", async (IniciarConGoogleCommand command, ISender sender, HttpContext http, CancellationToken ct) =>
                Results.Ok(Responder(http, await sender.Send(command, ct))))
            .Produces<AuthResponse>()
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitAuth);

        if (conContrasena)
        {
            MapContrasena(auth);
            MapRecuperacion(auth);
        }

        auth.MapPost("/refresh", async (ISender sender, HttpContext http, CancellationToken ct) =>
                Results.Ok(Responder(http, await sender.Send(new RefrescarCommand(http.Request.Cookies[Cookie]), ct))))
            .Produces<AuthResponse>()
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitSesion);

        auth.MapPost("/logout", async (ISender sender, HttpContext http, CancellationToken ct) =>
            {
                await sender.Send(new CerrarSesionCommand(http.Request.Cookies[Cookie]), ct);
                http.Response.Cookies.Delete(Cookie, OpcionesCookie(null));
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitSesion);

        auth.MapGet("/yo", async (ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ObtenerUsuarioQuery(Guid.Parse(user.FindFirstValue(Claims.UsuarioId)!)), ct)))
            .Produces<UsuarioDto>();
    }

    private void MapContrasena(RouteGroupBuilder auth)
    {
        auth.MapPost("/registro", async (RegistrarCommand command, ISender sender, HttpContext http, CancellationToken ct) =>
            {
                var sesion = await sender.Send(command, ct);
                return sesion is null
                    ? Results.Accepted(value: new RegistroPendienteResponse(true))
                    : Results.Created($"{Ruta}/yo", Responder(http, sesion));
            })
            .Produces<AuthResponse>(201)
            .Produces<RegistroPendienteResponse>(202)
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitAuth);

        auth.MapPost("/verificar", async (VerificarCorreoCommand command, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(command, ct);
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitAuth);

        auth.MapPost("/login", async (LoginCommand command, ISender sender, HttpContext http, CancellationToken ct) =>
                Results.Ok(Responder(http, await sender.Send(command, ct))))
            .Produces<AuthResponse>()
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitAuth);
    }

    private static void MapRecuperacion(RouteGroupBuilder auth)
    {
        // Responde igual exista o no la cuenta.
        auth.MapPost("/recuperar", async (SolicitarRecuperacionCommand command, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(command, ct);
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitAuth);

        auth.MapPost("/restablecer", async (RestablecerPasswordCommand command, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(command, ct);
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(ApiSetup.RateLimitAuth);
    }

    private AuthResponse Responder(HttpContext http, Sesion sesion)
    {
        http.Response.Cookies.Append(Cookie, sesion.RefreshToken, OpcionesCookie(sesion.RefreshExpiraEn));
        return new AuthResponse(sesion.AccessToken, sesion.ExpiraEn, sesion.Usuario);
    }

    private CookieOptions OpcionesCookie(DateTimeOffset? expira) => new()
    {
        HttpOnly = true,
        // Solo se desactiva en desarrollo sobre http (docker compose).
        Secure = configuration.GetValue("Auth:RefreshCookieSecure", true),
        SameSite = SameSiteMode.Strict,
        Path = Ruta,
        Expires = expira,
    };
}
