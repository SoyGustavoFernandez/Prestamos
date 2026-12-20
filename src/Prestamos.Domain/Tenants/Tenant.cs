using Prestamos.Domain.Common;

namespace Prestamos.Domain.Tenants;

public enum EstadoTenant
{
    Activo,
    Suspendido,
}

public sealed class Tenant : Entidad
{
    public const int NombreMaximo = 150;

    private Tenant()
    {
    }

    public Tenant(string nombre)
    {
        Renombrar(nombre);
    }

    public string Nombre { get; private set; } = string.Empty;

    public EstadoTenant Estado { get; private set; } = EstadoTenant.Activo;

    public void Renombrar(string nombre)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        if (limpio.Length is < 2 or > NombreMaximo)
        {
            throw new DomainException("nombre_invalido", "El nombre del negocio debe tener entre 2 y 150 caracteres.");
        }

        Nombre = limpio;
    }

    public void Suspender() => Estado = EstadoTenant.Suspendido;

    public void Activar() => Estado = EstadoTenant.Activo;
}
