using Prestamos.Application.Abstractions;

namespace Prestamos.Infrastructure;

public sealed class TenantActual : ITenantActual
{
    public Guid? TenantId { get; private set; }

    public Guid? UsuarioId { get; private set; }

    public void Establecer(Guid tenantId, Guid? usuarioId)
    {
        TenantId = tenantId;
        UsuarioId = usuarioId;
    }
}
