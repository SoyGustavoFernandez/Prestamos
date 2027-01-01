namespace Prestamos.Application.Abstractions;

/// <summary>Tenant y usuario de la operación en curso. Sin tenant no se lee ni se escribe nada de tenant.</summary>
public interface ITenantActual
{
    Guid? TenantId { get; }

    Guid? UsuarioId { get; }

    /// <summary>Con valor, el usuario es un cobrador y solo ve los clientes que tiene asignados.</summary>
    Guid? CobradorId { get; }

    void LimitarACobrador(Guid cobradorId);

    /// <summary>
    /// Solo para autenticación (JWT, token de API), registro y datos semilla. Nunca con un valor
    /// que venga del cuerpo, la ruta o la query de una petición.
    /// </summary>
    void Establecer(Guid tenantId, Guid? usuarioId);
}
