using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Abstractions;

/// <summary>
/// Crea los datos por defecto de un tenant nuevo (configuración, plantillas). Se ejecutan durante el
/// registro, con <see cref="ITenantActual"/> ya establecido y dentro de la misma transacción.
/// Basta con añadir las entidades al contexto; no hace falta guardar.
/// </summary>
public interface ITenantInicializador
{
    Task InicializarAsync(Tenant tenant, CancellationToken ct);
}
