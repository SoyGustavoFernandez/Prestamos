using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Correo;

namespace Prestamos.Infrastructure.Persistence;

internal sealed class ControlPlan(PrestamosDbContext db, ITenantActual tenantActual, TimeProvider reloj) : IControlPlan
{
    public const string AccionExportar = "ExportacionExcel";

    public async Task ExigirAsync(RecursoPlan recurso, CancellationToken ct)
    {
        var actual = await MiPlanAsync(ct);
        var (usado, tope, que) = recurso switch
        {
            RecursoPlan.PrestamoActivo => (actual.Uso.PrestamosActivos, actual.Limites.PrestamosActivos, "préstamos activos"),
            RecursoPlan.Contrato => (actual.Uso.Contratos, actual.Limites.Contratos, "contratos en PDF"),
            RecursoPlan.Exportacion => (actual.Uso.ExportacionesMes, actual.Limites.ExportacionesMes, "exportaciones de este mes"),
            RecursoPlan.Cliente => (actual.Uso.Clientes, actual.Limites.Clientes, "clientes activos"),
            _ => (actual.Uso.Cobradores, actual.Limites.Cobradores, "cobradores"),
        };
        if (actual.Plan == TipoPlan.Gratis && usado >= tope)
        {
            throw ApplicationError.Conflicto("plan_limite",
                $"Llegó al límite de su plan gratuito: {tope} {que}. Para seguir, pase a un plan de pago.");
        }
    }

    public async Task<MiPlanDto> MiPlanAsync(CancellationToken ct)
    {
        var id = tenantActual.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var ahora = reloj.GetUtcNow();
        var inicioMes = new DateTimeOffset(ahora.Year, ahora.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var uso = new UsoDto(
            await db.Prestamos.CountAsync(x => x.Estado == EstadoPrestamo.Activo || x.Estado == EstadoPrestamo.Prorrogado, ct),
            await db.Contratos.CountAsync(x => x.PdfGeneradoRuta != null, ct),
            await db.Auditoria.CountAsync(x => x.Accion == AccionExportar && x.CreadoEn >= inicioMes, ct),
            await db.Users.CountAsync(x => x.TenantId == id && x.Rol == Identity.RolUsuario.Cobrador && x.Activo, ct),
            await db.Clientes.CountAsync(x => x.Activo, ct));
        var limites = await db.LimitesPlan.AsNoTracking().SingleOrDefaultAsync(ct) ?? new LimitesPlan();
        return new MiPlanDto(tenant.PlanVigente(DateOnly.FromDateTime(ahora.UtcDateTime)), tenant.PlanHasta, limites.ADto(), uso);
    }
}

internal static class PlanMapeo
{
    public static PreciosDto Precios(this LimitesPlan l) => new(l.PrecioMensual, l.PrecioAnual, l.Yape, l.Whatsapp);

    public static LimitesDto ADto(this LimitesPlan l) =>
        new(l.PrestamosActivos, l.Contratos, l.ExportacionesMes, l.DiasResumen, l.Cobradores, l.Clientes);
}

/// <summary>
/// Única lectura que cruza negocios. Usa SQL de solo agregados (cantidades y el propietario de cada cuenta):
/// nunca devuelve clientes, préstamos ni contratos de nadie. Solo la invoca el dueño.
/// </summary>
internal sealed class ServicioDueno(PrestamosDbContext db, IConfiguration configuration, IColaCorreo cola) : IServicioDueno
{
    public async Task<bool> EsDuenoAsync(Guid usuarioId, CancellationToken ct)
    {
        var correo = configuration["Owner:Email"]?.Trim();
        return !string.IsNullOrEmpty(correo)
            && await db.Users.AnyAsync(x => x.Id == usuarioId && x.EmailConfirmed
                && x.NormalizedEmail == correo.ToUpperInvariant(), ct);
    }

    public async Task<PanelDto> PanelAsync(CancellationToken ct)
    {
        var cuentas = await db.Database.SqlQuery<CuentaResumenDto>($"""
            SELECT t.Id, t.Nombre AS Negocio, ISNULL(u.Nombre, '') AS Propietario, ISNULL(u.Email, '') AS Correo,
                   t.CreadoEn,
                   (SELECT MAX(r.CreadoEn) FROM RefreshTokens r JOIN AspNetUsers x ON x.Id = r.UsuarioId WHERE x.TenantId = t.Id) AS UltimoIngresoEn,
                   t.[Plan], t.PlanHasta,
                   (SELECT COUNT(*) FROM Clientes c WHERE c.TenantId = t.Id) AS Clientes,
                   (SELECT COUNT(*) FROM Prestamos p WHERE p.TenantId = t.Id) AS Prestamos,
                   (SELECT COUNT(*) FROM Prestamos p WHERE p.TenantId = t.Id AND p.Estado IN ('Activo', 'Prorrogado')) AS PrestamosActivos,
                   (SELECT COUNT(*) FROM Contratos k WHERE k.TenantId = t.Id AND k.PdfGeneradoRuta IS NOT NULL) AS Contratos,
                   (SELECT COUNT(*) FROM Auditoria a WHERE a.TenantId = t.Id AND a.Accion = 'ExportacionExcel') AS Exportaciones
            FROM Tenants t
            OUTER APPLY (SELECT TOP 1 Nombre, Email FROM AspNetUsers WHERE TenantId = t.Id AND Rol = 'Administrador' ORDER BY Id) u
            """).ToListAsync(ct);
        var limites = await db.LimitesPlan.AsNoTracking().SingleOrDefaultAsync(ct) ?? new LimitesPlan();
        return new PanelDto([.. cuentas.OrderByDescending(x => x.CreadoEn)], limites.ADto(), limites.Precios());
    }

    public async Task CambiarPlanAsync(Guid tenantId, TipoPlan plan, DateOnly? hasta, CancellationToken ct)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.Id == tenantId, ct) ?? throw ApplicationError.NoEncontrado();
        tenant.CambiarPlan(plan, hasta);
        await db.SaveChangesAsync(ct);
        if (plan == TipoPlan.Pago)
        {
            await AvisarActivacionAsync(tenant, ct);
        }
    }

    public async Task<PlanesDto> PlanesAsync(CancellationToken ct)
    {
        var limites = await db.LimitesPlan.AsNoTracking().SingleOrDefaultAsync(ct) ?? new LimitesPlan();
        return new PlanesDto(limites.Precios(), limites.ADto(),
            limites.Qr is null ? null : $"data:{limites.QrTipo};base64,{Convert.ToBase64String(limites.Qr)}");
    }

    public async Task CambiarQrAsync(byte[]? imagen, CancellationToken ct)
    {
        var limites = await FilaAsync(ct);
        limites.CambiarQr(imagen);
        await db.SaveChangesAsync(ct);
    }

    public async Task CambiarPreciosAsync(PreciosDto precios, CancellationToken ct)
    {
        var limites = await FilaAsync(ct);
        limites.CambiarPrecios(precios.PrecioMensual, precios.PrecioAnual, precios.Yape, precios.Whatsapp);
        await db.SaveChangesAsync(ct);
    }

    private async Task AvisarActivacionAsync(Tenant tenant, CancellationToken ct)
    {
        var propietario = await db.Users.AsNoTracking()
            .Where(x => x.TenantId == tenant.Id && x.Rol == Identity.RolUsuario.Administrador)
            .Select(x => new { x.Email, x.Nombre }).FirstOrDefaultAsync(ct);
        if (propietario?.Email is { } email)
        {
            var vence = tenant.PlanHasta is { } f ? $"Está activo hasta el {f:dd/MM/yyyy}." : "No tiene fecha de vencimiento.";
            if (CorreosPlan.Crear(configuration, email, propietario.Nombre, "Su plan de pago está activo",
                $"Gracias. El plan de pago de {tenant.Nombre} ya está activo.", vence) is { } correo)
            {
                cola.Encolar(correo);
            }
        }
    }

    private async Task<LimitesPlan> FilaAsync(CancellationToken ct)
    {
        var limites = await db.LimitesPlan.SingleOrDefaultAsync(ct);
        if (limites is null)
        {
            limites = new LimitesPlan();
            db.LimitesPlan.Add(limites);
        }

        return limites;
    }

    public async Task CambiarLimitesAsync(LimitesDto l, CancellationToken ct)
    {
        var limites = await FilaAsync(ct);
        limites.Cambiar(l.PrestamosActivos, l.Contratos, l.ExportacionesMes, l.DiasResumen, l.Cobradores, l.Clientes);
        await db.SaveChangesAsync(ct);
    }
}
