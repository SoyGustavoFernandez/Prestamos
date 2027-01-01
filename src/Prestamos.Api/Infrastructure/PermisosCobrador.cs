using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Prestamos.Infrastructure.Identity;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Api.Infrastructure;

/// <summary>
/// Un cobrador solo puede lo que está en esta lista: ver lo suyo, registrar pagos y abrir recordatorios.
/// Todo lo demás, incluido lo que se agregue más adelante, responde 403.
/// </summary>
internal sealed partial class PermisosCobradorMiddleware(RequestDelegate next)
{
    [GeneratedRegex(@"^GET /api/v1/(tablero|configuracion|clientes/[0-9a-f-]{36}|prestamos(/[0-9a-f-]{36})?)$"
        + @"|^POST /api/v1/(clientes/buscar|prestamos/[0-9a-f-]{36}/pagos(/vista-previa)?|prestamos/[0-9a-f-]{36}/cuotas/[0-9a-f-]{36}/recordatorio)$"
        + @"|^(GET|POST) /api/v1/auth/[a-z]+$", RegexOptions.IgnoreCase)]
    private static partial Regex Permitido();

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.FindFirstValue(Claims.Rol) != nameof(RolUsuario.Cobrador))
        {
            await next(context);
            return;
        }

        var id = Guid.Parse(context.User.FindFirstValue(Claims.UsuarioId)!);
        // Se consulta en cada petición: quitarle el acceso surte efecto de inmediato.
        var activo = await context.RequestServices.GetRequiredService<PrestamosDbContext>()
            .Users.AnyAsync(x => x.Id == id && x.Activo, context.RequestAborted);
        if (!activo || !Permitido().IsMatch($"{context.Request.Method} {context.Request.Path}"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }
}
