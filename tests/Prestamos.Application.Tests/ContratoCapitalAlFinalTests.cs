using Prestamos.Application.Contratos;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Tests;

public class ContratoCapitalAlFinalTests
{
    [Theory]
    [InlineData(FormaPagoCapital.AlFinal, "20% mensual", "Mensual (solo interés; capital al final)", "20.00 (la última, S/ 120.00)", "160.00")]
    [InlineData(FormaPagoCapital.Repartido, "20%", "Mensual", "40.00", "120.00")]
    public void Los_marcadores_describen_la_forma_de_pago(
        FormaPagoCapital forma, string tasa, string modalidad, string montoCuota, string total)
    {
        var hoy = new DateOnly(2026, 12, 20);
        var cliente = new Cliente(new DatosCliente("Juan", "Ejemplo", "00000000", "900000000", null, null, null));
        var prestamo = Prestamo.Crear("P-000001", cliente.Id, new CondicionesPrestamo(
            100m, TipoInteres.Tasa, 0.20m, null, Modalidad.Mensual, ReglaMensual.DiaFijo, 20, 3, null, hoy, null, 0.01m, forma),
            null, DateTimeOffset.UnixEpoch);

        var (valores, filas) = ContratoMapeo.Armar(prestamo, cliente, new ConfiguracionTenant(), hoy);

        valores["Prestamo.TasaInteres"].Should().Be(tasa);
        valores["Prestamo.Modalidad"].Should().Be(modalidad);
        valores["Prestamo.MontoCuota"].Should().Be(montoCuota);
        valores["Prestamo.Total"].Should().Be(total);
        filas.Should().HaveCount(3);
    }
}
