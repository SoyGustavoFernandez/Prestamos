using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Abstractions;
using Prestamos.Domain.Auditoria;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Infrastructure.Persistence;

internal sealed class PrestamosRepositorio(PrestamosDbContext db, ITenantActual tenant, IConfiguracionRepositorio configuraciones)
    : IPrestamosRepositorio
{
    public Task<Prestamo?> ObtenerAsync(Guid id, CancellationToken ct) =>
        db.Prestamos
            .Include(p => p.Cuotas)
            .Include(p => p.Pagos).ThenInclude(x => x.Aplicaciones)
            .Include(p => p.Eventos)
            .Include(p => p.Contrato)
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == id, ct);

    public void Agregar(Prestamo prestamo) => db.Prestamos.Add(prestamo);

    public Task<Pago?> BuscarPagoPorClaveAsync(Guid clave, CancellationToken ct) =>
        db.Pagos.AsNoTracking().SingleOrDefaultAsync(p => p.IdempotencyKey == clave, ct);

    public async Task<string> SiguienteCodigoAsync(CancellationToken ct)
    {
        await configuraciones.ObtenerAsync(ct); // garantiza que exista la fila del contador
        var numero = new SqlParameter("@n", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE ConfiguracionesTenant SET @n = UltimoNumeroPrestamo = UltimoNumeroPrestamo + 1 WHERE TenantId = @t",
            [numero, new SqlParameter("@t", tenant.TenantId)],
            ct);
        return $"P-{(int)numero.Value:000000}";
    }
}

internal sealed class ClientesRepositorio(PrestamosDbContext db) : IClientesRepositorio
{
    public Task<Cliente?> ObtenerAsync(Guid id, CancellationToken ct) => db.Clientes.SingleOrDefaultAsync(c => c.Id == id, ct);

    public void Agregar(Cliente cliente) => db.Clientes.Add(cliente);

    public Task<bool> ExisteDniAsync(string dni, Guid? excluirId, CancellationToken ct) =>
        db.Clientes.AnyAsync(c => c.Dni == dni && c.Id != excluirId, ct);
}

internal sealed class ConfiguracionRepositorio(PrestamosDbContext db, ITenantActual tenant) : IConfiguracionRepositorio
{
    public async Task<ConfiguracionTenant> ObtenerAsync(CancellationToken ct)
    {
        var config = await db.Configuraciones.SingleOrDefaultAsync(ct);
        if (config is not null)
        {
            return config;
        }

        // Tenant dado de alta antes de existir esta configuración: se inicializa una sola vez.
        var iniciales = Domain.Tenants.DatosIniciales.Crear();
        db.AddRange(iniciales);
        await db.SaveChangesAsync(ct);
        return iniciales.OfType<ConfiguracionTenant>().Single();
    }

    public Task<Tenant> ObtenerTenantAsync(CancellationToken ct) =>
        db.Tenants.SingleAsync(t => t.Id == tenant.TenantId, ct);

    public async Task<IReadOnlyList<PlantillaMensaje>> PlantillasMensajeAsync(CancellationToken ct)
    {
        await ObtenerAsync(ct);
        return await db.PlantillasMensaje.ToListAsync(ct);
    }

    public async Task<PlantillaContrato> PlantillaContratoActivaAsync(CancellationToken ct)
    {
        await ObtenerAsync(ct);
        return await db.PlantillasContrato.Where(p => p.Activa).OrderByDescending(p => p.Version).FirstAsync(ct);
    }

    public async Task<IReadOnlyList<PlantillaContrato>> VersionesContratoAsync(CancellationToken ct)
    {
        await ObtenerAsync(ct);
        return await db.PlantillasContrato.ToListAsync(ct);
    }

    public void AgregarPlantillaContrato(PlantillaContrato plantilla) => db.PlantillasContrato.Add(plantilla);

    public async Task<IReadOnlyList<TokenApi>> TokensAsync(CancellationToken ct) => await db.TokensApi.ToListAsync(ct);

    public Task<TokenApi?> ObtenerTokenAsync(Guid id, CancellationToken ct) => db.TokensApi.SingleOrDefaultAsync(t => t.Id == id, ct);

    public void AgregarToken(TokenApi token) => db.TokensApi.Add(token);
}

internal sealed class AuditoriaRepositorio(PrestamosDbContext db) : IAuditoria
{
    private static readonly JsonSerializerOptions Opciones = new() { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    public void Registrar(string accion, string entidad, Guid entidadId, object? datos = null) =>
        db.Auditoria.Add(new RegistroAuditoria(accion, entidad, entidadId, datos is null ? null : JsonSerializer.Serialize(datos, Opciones)));
}

/// <summary>Se ejecuta al registrar un tenant: configuración y plantillas por defecto (D-F12).</summary>
internal sealed class TenantInicializador(PrestamosDbContext db) : ITenantInicializador
{
    public Task InicializarAsync(Tenant tenant, CancellationToken ct)
    {
        db.AddRange(Domain.Tenants.DatosIniciales.Crear());
        return Task.CompletedTask;
    }
}
