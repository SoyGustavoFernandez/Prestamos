using Prestamos.Domain.Common;
using Prestamos.Domain.Tenants;

namespace Prestamos.Domain.Tests;

public class TenantTests
{
    [Fact]
    public void Un_tenant_nuevo_queda_activo_con_el_nombre_limpio()
    {
        var tenant = new Tenant("  Créditos Demo  ");

        tenant.Nombre.Should().Be("Créditos Demo");
        tenant.Estado.Should().Be(EstadoTenant.Activo);
        tenant.Id.Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    public void Rechaza_nombres_no_validos(string nombre)
    {
        var accion = () => new Tenant(nombre);

        accion.Should().Throw<DomainException>().Which.Codigo.Should().Be("nombre_invalido");
    }

    [Fact]
    public void El_dominio_no_depende_de_nada_externo()
    {
        typeof(Tenant).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Should().OnlyContain(n => n.StartsWith("System", StringComparison.Ordinal));
    }
}
