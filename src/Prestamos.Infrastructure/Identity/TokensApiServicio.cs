using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Tablero;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Infrastructure.Identity;

/// <summary>Resultado de validar un token `pst_…`.</summary>
public sealed record TokenValidado(Guid TenantId, Guid TokenId);

/// <summary>
/// Única búsqueda sin filtro de tenant (ADR 0002): el tenant se deduce del token. Solo hay coincidencia exacta
/// de hash SHA-256; el token en claro nunca se guarda.
/// </summary>
public sealed class TokensApiServicio(PrestamosDbContext db, TimeProvider reloj)
{
    public async Task<TokenValidado?> ValidarAsync(string token, CancellationToken ct)
    {
        if (!token.StartsWith(TokensApi.Prefijo, StringComparison.Ordinal) || token.Length > 128)
        {
            return null;
        }

        var hash = TokensApi.Hash(token);
        var encontrado = await db.TokensApi.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.Hash == hash && t.RevocadoEn == null)
            .Select(t => new { t.Id, t.TenantId, Tenant = db.Tenants.Where(x => x.Id == t.TenantId).Select(x => x.Estado).First() })
            .SingleOrDefaultAsync(ct);
        if (encontrado is null || encontrado.Tenant != Domain.Tenants.EstadoTenant.Activo)
        {
            return null;
        }

        // Solo informativo; no pasa por el guardado de tenant (ExecuteUpdate acotado por id y tenant).
        var ahora = reloj.GetUtcNow();
        await db.TokensApi.IgnoreQueryFilters()
            .Where(t => t.Id == encontrado.Id && t.TenantId == encontrado.TenantId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UltimoUsoEn, ahora), ct);
        return new TokenValidado(encontrado.TenantId, encontrado.Id);
    }
}
