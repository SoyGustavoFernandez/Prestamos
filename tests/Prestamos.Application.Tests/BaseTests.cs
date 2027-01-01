using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Application.Mediator;

namespace Prestamos.Application.Tests;

public class BaseTests
{
    [Fact]
    public void Hoy_se_calcula_en_la_zona_del_tenant()
    {
        // 02:00 UTC del 21 es todavía el 20 en Lima (UTC-5).
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 21, 2, 0, 0, TimeSpan.Zero));

        reloj.HoyEn(RelojTenant.ZonaPorDefecto).Should().Be(new DateOnly(2026, 12, 20));
    }

    [Fact]
    public async Task El_mediador_valida_antes_de_ejecutar_el_handler()
    {
        // No hay IServicioAutenticacion registrado: si llegara al handler fallaría de otra forma.
        await using var services = new ServiceCollection().AddApplication().BuildServiceProvider();
        using var scope = services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var accion = () => sender.Send(new RegistrarCommand("x", "", "no-es-correo", "corta"));

        (await accion.Should().ThrowAsync<ValidationException>()).Which.Errors
            .Select(e => e.PropertyName).Distinct()
            .Should().BeEquivalentTo("NombreNegocio", "Nombre", "Email", "Password", "AceptaTerminos");
    }

    [Fact]
    public void Application_solo_depende_de_Domain_dentro_de_la_solucion()
    {
        typeof(ApplicationError).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("Prestamos", StringComparison.Ordinal))
            .Should().OnlyContain(n => n == "Prestamos.Domain");
        typeof(ApplicationError).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Should().NotContain(n => n.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                || n.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }
}
