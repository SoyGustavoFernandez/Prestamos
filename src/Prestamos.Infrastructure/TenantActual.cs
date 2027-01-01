using Prestamos.Application.Abstractions;

namespace Prestamos.Infrastructure;

public sealed class TenantActual : ITenantActual
{
    public Guid? TenantId { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public Guid? CobradorId { get; private set; }

    public void LimitarACobrador(Guid cobradorId) => CobradorId = cobradorId;

    public void Establecer(Guid tenantId, Guid? usuarioId)
    {
        TenantId = tenantId;
        UsuarioId = usuarioId;
    }
}
