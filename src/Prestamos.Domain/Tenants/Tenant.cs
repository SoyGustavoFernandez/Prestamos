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

    public TipoPlan Plan { get; private set; } = TipoPlan.Gratis;

    /// <summary>Último día del plan de pago; null = sin vencimiento.</summary>
    public DateOnly? PlanHasta { get; private set; }

    public void CambiarPlan(TipoPlan plan, DateOnly? hasta)
    {
        Plan = plan;
        PlanHasta = plan == TipoPlan.Pago ? hasta : null;
    }

    public TipoPlan PlanVigente(DateOnly hoy) =>
        Plan == TipoPlan.Pago && (PlanHasta is null || PlanHasta >= hoy) ? TipoPlan.Pago : TipoPlan.Gratis;

    public bool ResumenPorCorreo { get; private set; }

    /// <summary>Primer día en que se activó: desde ahí corre la prueba del plan gratuito.</summary>
    public DateOnly? ResumenDesde { get; private set; }

    public DateOnly? UltimoResumen { get; private set; }

    public void CambiarResumen(bool activo, DateOnly hoy)
    {
        ResumenPorCorreo = activo;
        if (activo)
        {
            ResumenDesde ??= hoy;
        }
    }

    public void MarcarResumen(DateOnly hoy) => UltimoResumen = hoy;

    /// <summary>Vencimiento del que ya se avisó, para enviar un solo correo.</summary>
    public DateOnly? AvisoVencimiento { get; private set; }

    public void MarcarAvisoVencimiento() => AvisoVencimiento = PlanHasta;

    public void Suspender() => Estado = EstadoTenant.Suspendido;

    public void Activar() => Estado = EstadoTenant.Activo;
}
