using System.Text.RegularExpressions;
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

internal sealed partial class SecurityHeadersMiddleware(
    RequestDelegate next, IWebHostEnvironment entorno, IConfiguration configuracion)
{
    // La misma política que web/nginx.conf aplica a la aplicación Angular.
    private const string CspWeb =
        "default-src 'self'; script-src 'self' https://accounts.google.com/gsi/client; "
        + "style-src 'self' 'unsafe-inline' https://accounts.google.com/gsi/style; img-src 'self' data: blob:; "
        + "font-src 'self'; connect-src 'self' https://accounts.google.com/gsi/; frame-src https://accounts.google.com/gsi/; "
        + "worker-src 'self'; manifest-src 'self'; object-src 'none'; "
        + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    private readonly bool _sirveWeb = AplicacionWeb.Incluida(entorno);

    // QA no debe aparecer en los buscadores.
    private readonly bool _ocultarEnBuscadores = configuracion.GetValue<bool>("Buscadores:Ocultar");

    [GeneratedRegex(@"-[A-Z0-9]{8}\.(js|css|woff2)$")]
    private static partial Regex ArchivoConHash();

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            var ruta = context.Request.Path;
            var esWeb = _sirveWeb && !AplicacionWeb.EsRutaDeApi(ruta);
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            // El botón de Google comprueba el origen de la página: la web envía solo el origen a otros sitios.
            headers["Referrer-Policy"] = esWeb ? "strict-origin-when-cross-origin" : "no-referrer";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers.ContentSecurityPolicy = esWeb ? CspWeb : "default-src 'none'; frame-ancestors 'none'";
            headers.CacheControl = !esWeb ? "no-store"
                : ArchivoConHash().IsMatch(ruta.Value ?? string.Empty) ? "public, max-age=31536000, immutable"
                : "no-cache";
            if (_ocultarEnBuscadores)
            {
                headers["X-Robots-Tag"] = "noindex, nofollow";
            }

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
            if (context.User.FindFirst(Claims.Rol)?.Value == nameof(RolUsuario.Cobrador))
            {
                tenant.LimitarACobrador(usuarioId);
            }
        }

        return next(context);
    }
}
