using Prestamos.Application.Abstractions;
using Prestamos.Infrastructure.Identity;
using Serilog.Context;

namespace Prestamos.Api.Infrastructure;

internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string Cabecera = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        var recibido = context.Request.Headers[Cabecera].ToString();

        // Solo se acepta un formato estricto para evitar inyección en los logs.
        var id = recibido.Length is > 0 and <= 64 && recibido.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? recibido
            : Guid.NewGuid().ToString("N");

        context.TraceIdentifier = id;
        context.Response.Headers[Cabecera] = id;
        using (LogContext.PushProperty("CorrelationId", id))
        {
            await next(context);
        }
    }
}

internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        return next(context);
    }
}

/// <summary>El tenant sale solo del token autenticado (RN-01).</summary>
internal sealed class TenantMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context, ITenantActual tenant)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && Guid.TryParse(context.User.FindFirst(Claims.TenantId)?.Value, out var tenantId)
            && Guid.TryParse(context.User.FindFirst(Claims.UsuarioId)?.Value, out var usuarioId))
        {
            tenant.Establecer(tenantId, usuarioId);
        }

        return next(context);
    }
}
