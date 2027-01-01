using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;

namespace Prestamos.Infrastructure.Persistence;

/// <summary>Todas las consultas pasan por el filtro global: solo se lee y borra el tenant en curso.</summary>
internal sealed class ServicioCuenta(
    PrestamosDbContext db, ITenantActual tenantActual, IAlmacenamientoArchivos archivos, TimeProvider reloj)
    : IServicioCuenta
{
    public async Task<object> ExportarAsync(CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(x => x.Id == Tenant(), ct);
        var usuarios = await db.Users.AsNoTracking().Where(x => x.TenantId == tenant.Id)
            .Select(x => new { x.Nombre, x.Email, x.TerminosAceptadosEn }).ToListAsync(ct);
        var clientes = await db.Clientes.AsNoTracking().ToListAsync(ct);
        var prestamos = await db.Prestamos.AsNoTracking()
            .Include(x => x.Cuotas)
            .Include(x => x.Pagos).ThenInclude(x => x.Aplicaciones)
            .Include(x => x.Contrato)
            .AsSplitQuery()
            .ToListAsync(ct);

        return new
        {
            generadoEn = reloj.GetUtcNow(),
            negocio = tenant.Nombre,
            usuarios,
            configuracion = await db.Configuraciones.AsNoTracking().ToListAsync(ct),
            clientes,
            prestamos,
        };
    }

    public async Task EliminarAsync(string confirmacion, CancellationToken ct)
    {
        var id = Tenant();
        var tenant = await db.Tenants.SingleAsync(x => x.Id == id, ct);
        if (!string.Equals(confirmacion.Trim(), tenant.Nombre, StringComparison.Ordinal))
        {
            throw ApplicationError.Conflicto("confirmacion_incorrecta", "Escriba el nombre de su negocio tal como aparece.");
        }

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // El orden respeta las claves foráneas; lo dependiente de préstamos y pagos cae en cascada.
        await db.Pagos.ExecuteDeleteAsync(ct);
        await db.EventosPrestamo.ExecuteDeleteAsync(ct);
        await db.Contratos.ExecuteDeleteAsync(ct);
        await db.Cuotas.ExecuteDeleteAsync(ct);
        await db.Prestamos.ExecuteDeleteAsync(ct);
        await db.Clientes.ExecuteDeleteAsync(ct);
        await db.Configuraciones.ExecuteDeleteAsync(ct);
        await db.PlantillasMensaje.ExecuteDeleteAsync(ct);
        await db.PlantillasContrato.ExecuteDeleteAsync(ct);
        await db.TokensApi.ExecuteDeleteAsync(ct);
        await db.Auditoria.ExecuteDeleteAsync(ct);
        await db.Users.Where(x => x.TenantId == id).ExecuteDeleteAsync(ct);
        await db.Tenants.Where(x => x.Id == id).ExecuteDeleteAsync(ct);
        await transaccion.CommitAsync(ct);

        await archivos.EliminarDelTenantAsync(ct);
    }

    private Guid Tenant() => tenantActual.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
}
