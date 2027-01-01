using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Infrastructure.Identity;

internal sealed class ServicioCobradores(
    PrestamosDbContext db,
    UserManager<Usuario> usuarios,
    ITenantActual tenantActual,
    IControlPlan plan,
    IServicioRecuperacion recuperacion,
    TimeProvider reloj) : IServicioCobradores
{
    public async Task<IReadOnlyList<CobradorDto>> ListarAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(x => x.TenantId == Tenant() && x.Rol == RolUsuario.Cobrador)
            .OrderBy(x => x.Nombre)
            .Select(x => new CobradorDto(x.Id, x.Nombre, x.Email!, x.Activo, db.Clientes.Count(c => c.CobradorId == x.Id)))
            .ToListAsync(ct);

    public async Task CrearAsync(string nombre, string correo, CancellationToken ct)
    {
        if (!recuperacion.Disponible)
        {
            throw ApplicationError.Conflicto("correo_no_disponible",
                "Para agregar cobradores el sistema debe poder enviarles el correo con su contraseña.");
        }

        await plan.ExigirAsync(RecursoPlan.Cobrador, ct);
        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(), UserName = correo, Email = correo, Nombre = nombre,
            TenantId = Tenant(), Rol = RolUsuario.Cobrador,
        };
        if (!(await usuarios.CreateAsync(usuario)).Succeeded)
        {
            throw ApplicationError.Conflicto("email_en_uso", "Ya existe una cuenta con ese correo.");
        }

        // Le llega el enlace para poner su contraseña.
        await recuperacion.SolicitarAsync(correo, ct);
    }

    public async Task CambiarEstadoAsync(Guid id, bool activo, CancellationToken ct)
    {
        var usuario = await CobradorAsync(id, ct);
        if (activo && !usuario.Activo)
        {
            await plan.ExigirAsync(RecursoPlan.Cobrador, ct);
        }

        usuario.Activo = activo;
        await db.SaveChangesAsync(ct);
        if (!activo)
        {
            var ahora = reloj.GetUtcNow();
            await db.RefreshTokens.Where(x => x.UsuarioId == id && x.RevocadoEn == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadoEn, ahora), ct);
        }
    }

    public async Task<Guid?> DeClienteAsync(Guid clienteId, CancellationToken ct) =>
        (await db.Clientes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == clienteId, ct)
            ?? throw ApplicationError.NoEncontrado()).CobradorId;

    public async Task AsignarAsync(Guid clienteId, Guid? cobradorId, CancellationToken ct)
    {
        var cliente = await db.Clientes.SingleOrDefaultAsync(x => x.Id == clienteId, ct) ?? throw ApplicationError.NoEncontrado();
        if (cobradorId is { } id)
        {
            await CobradorAsync(id, ct);
        }

        cliente.AsignarCobrador(cobradorId);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Usuario> CobradorAsync(Guid id, CancellationToken ct) =>
        await db.Users.SingleOrDefaultAsync(x => x.Id == id && x.TenantId == Tenant() && x.Rol == RolUsuario.Cobrador, ct)
        ?? throw ApplicationError.NoEncontrado();

    private Guid Tenant() => tenantActual.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
}
