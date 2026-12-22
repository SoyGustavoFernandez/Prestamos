using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Abstractions;
using Prestamos.Infrastructure.Persistence;
using static Prestamos.Api.IntegrationTests.Sesion;

namespace Prestamos.Api.IntegrationTests;

/// <summary>RN-14 (backlog T22): cada acción queda auditada con usuario y fecha UTC, sin DNI ni teléfono.</summary>
[Collection("api")]
public class AuditoriaTests(ApiFixture fixture)
{
    [Fact]
    public async Task Las_acciones_de_RN_14_quedan_auditadas_con_usuario_fecha_UTC_y_sin_datos_personales()
    {
        var inicio = DateTimeOffset.UtcNow.AddMinutes(-1);
        var s = await Sesion.NuevaAsync(fixture.Factory);
        const string dni = "70654321";
        const string telefono = "912345670";
        var cliente = await s.ClienteAsync(dni, telefono);

        // Pago y anulación
        var p = await s.PrestamoAsync(cliente, Diario(1000m, 10));
        var id = p.GetProperty("id").GetGuid();
        var pago = (await s.PagarAsync(p, 50m)).Ok(HttpStatusCode.Created);
        var trasAnular = (await s.Post($"/api/v1/prestamos/{id}/pagos/{pago["pago"].GetProperty("id").GetGuid()}/anular",
            new { motivo = "Error de registro", version = pago["prestamo"].GetProperty("version").GetString() })).Ok().Json;

        // Corrección de fecha y anulación del préstamo
        var cuota = trasAnular.GetProperty("cuotas")[0].GetProperty("id").GetGuid();
        var corregido = (await s.Put($"/api/v1/prestamos/{id}/cuotas/{cuota}/fecha",
            new { nuevaFecha = Hoy.AddDays(3).ToString("yyyy-MM-dd"), motivo = "Fecha mal digitada", version = trasAnular.GetProperty("version").GetString() })).Ok().Json;
        (await s.Post($"/api/v1/prestamos/{id}/anular", new { motivo = "Registrado por error", version = corregido.GetProperty("version").GetString() })).Ok();

        // Prórroga y renovación
        var libre = await s.PrestamoAsync(cliente, FechaLibre(500m));
        var prorrogado = (await s.Post($"/api/v1/prestamos/{libre.GetProperty("id").GetGuid()}/prorroga", new
        {
            idempotencyKey = Guid.NewGuid(),
            version = libre.GetProperty("version").GetString(),
            fechaPago = Hoy.ToString("yyyy-MM-dd"),
            medio = "Efectivo",
        })).Ok(HttpStatusCode.Created)["prestamo"];
        (await s.Post($"/api/v1/prestamos/{libre.GetProperty("id").GetGuid()}/renovacion", new
        {
            idempotencyKey = Guid.NewGuid(),
            version = prorrogado.GetProperty("version").GetString(),
            nuevo = Diario(2000m, 5),
        })).Ok(HttpStatusCode.Created);

        // Configuración
        var configuracion = (await s.Get("/api/v1/configuracion")).Ok().Json;
        (await s.Put("/api/v1/configuracion", configuracion)).Ok();

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITenantActual>().Establecer(s.TenantId, null);
        var registros = await scope.ServiceProvider.GetRequiredService<PrestamosDbContext>().Auditoria.AsNoTracking().ToListAsync();

        registros.Select(r => r.Accion).Should().Contain(
        [
            "PrestamoCreado", "PagoRegistrado", "PagoAnulado", "FechaCorregida", "PrestamoAnulado",
            "PrestamoProrrogado", "PrestamoRenovado", "ConfiguracionActualizada",
        ]);
        registros.Should().AllSatisfy(r =>
        {
            r.CreadoPor.Should().NotBeNull();
            r.CreadoEn.Offset.Should().Be(TimeSpan.Zero);
            r.CreadoEn.Should().BeOnOrAfter(inicio);
            (r.DatosJson ?? string.Empty).Should().NotContain(dni).And.NotContain(telefono);
        });
    }
}
