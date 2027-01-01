using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Prestamos.Application.Abstractions;
using Prestamos.Domain.Auditoria;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Identity;

namespace Prestamos.Infrastructure.Persistence;

public class PrestamosDbContext(
    DbContextOptions<PrestamosDbContext> options,
    ITenantActual tenantActual,
    TimeProvider reloj)
    : IdentityUserContext<Usuario, Guid>(options), IUnidadDeTrabajo
{
    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<LimitesPlan> LimitesPlan => Set<LimitesPlan>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<Prestamo> Prestamos => Set<Prestamo>();

    public DbSet<Cuota> Cuotas => Set<Cuota>();

    public DbSet<Pago> Pagos => Set<Pago>();

    public DbSet<AplicacionPago> AplicacionesPago => Set<AplicacionPago>();

    public DbSet<EventoPrestamo> EventosPrestamo => Set<EventoPrestamo>();

    public DbSet<Contrato> Contratos => Set<Contrato>();

    public DbSet<ConfiguracionTenant> Configuraciones => Set<ConfiguracionTenant>();

    public DbSet<PlantillaMensaje> PlantillasMensaje => Set<PlantillaMensaje>();

    public DbSet<PlantillaContrato> PlantillasContrato => Set<PlantillaContrato>();

    public DbSet<TokenApi> TokensApi => Set<TokenApi>();

    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();

    /// <summary>Usado por el filtro global; EF lo evalúa en cada instancia del contexto.</summary>
    private Guid TenantIdActual => tenantActual.TenantId ?? Guid.Empty;

    /// <summary>null salvo para un cobrador.</summary>
    private Guid? CobradorIdActual => tenantActual.CobradorId;

    /// <summary>Convierte los errores de concurrencia, interbloqueo y unicidad en excepciones de aplicación.</summary>
    public async Task<int> GuardarCambiosAsync(CancellationToken ct)
    {
        try
        {
            return await SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrenciaException();
        }
        catch (DbUpdateException e) when (e.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            throw new ViolacionUnicaException();
        }
        catch (Exception e) when (e.GetBaseException() is SqlException { Number: 1205 })
        {
            throw new ConcurrenciaException();
        }
    }

    public void Descartar() => ChangeTracker.Clear();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AplicarReglas();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AplicarReglas();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(PrestamosDbContext).Assembly);

        // Debe ir al final: cubre toda entidad registrada que pertenezca a un tenant.
        foreach (var entityType in builder.Model.GetEntityTypes().ToList())
        {
            var clr = entityType.ClrType;
            if (entityType.IsOwned() || !typeof(IPerteneceATenant).IsAssignableFrom(clr))
            {
                continue;
            }

            var e = Expression.Parameter(clr, "e");
            var filtro = Expression.Lambda(
                Expression.Equal(
                    Expression.Property(e, nameof(IPerteneceATenant.TenantId)),
                    Expression.Property(Expression.Constant(this, typeof(PrestamosDbContext)), nameof(TenantIdActual))),
                e);
            builder.Entity(clr).HasQueryFilter(filtro);
            builder.Entity(clr).HasIndex(nameof(IPerteneceATenant.TenantId));
        }

        // Un cobrador solo ve lo de sus clientes. Estos filtros sustituyen al general e incluyen el de tenant.
        builder.Entity<Cliente>().HasQueryFilter(e => e.TenantId == TenantIdActual
            && (CobradorIdActual == null || e.CobradorId == CobradorIdActual));
        builder.Entity<Prestamo>().HasQueryFilter(e => e.TenantId == TenantIdActual
            && (CobradorIdActual == null || Clientes.Any(c => c.Id == e.ClienteId)));
        builder.Entity<Cuota>().HasQueryFilter(e => e.TenantId == TenantIdActual
            && (CobradorIdActual == null || Prestamos.Any(p => p.Id == e.PrestamoId)));
        builder.Entity<Pago>().HasQueryFilter(e => e.TenantId == TenantIdActual
            && (CobradorIdActual == null || Prestamos.Any(p => p.Id == e.PrestamoId)));
        builder.Entity<EventoPrestamo>().HasQueryFilter(e => e.TenantId == TenantIdActual
            && (CobradorIdActual == null || Prestamos.Any(p => p.Id == e.PrestamoId)));
        builder.Entity<Contrato>().HasQueryFilter(e => e.TenantId == TenantIdActual
            && (CobradorIdActual == null || Prestamos.Any(p => p.Id == e.PrestamoId)));
    }

    private void AplicarReglas()
    {
        ChangeTracker.DetectChanges();
        var ahora = reloj.GetUtcNow();
        var usuarioId = tenantActual.UsuarioId;

        foreach (var entry in ChangeTracker.Entries()
                     .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.Entity is IPerteneceATenant)
            {
                ProtegerTenant(entry);
            }

            if (entry.Entity is Entidad entidad)
            {
                if (entry.State == EntityState.Added)
                {
                    entidad.MarcarCreacion(ahora, usuarioId);
                }
                else if (entry.State == EntityState.Modified)
                {
                    entidad.MarcarModificacion(ahora, usuarioId);
                }
            }
        }
    }

    private void ProtegerTenant(EntityEntry entry)
    {
        var actual = tenantActual.TenantId
            ?? throw new TenantNoAutorizadoException("No hay tenant en el contexto de la operación.");
        var propiedad = entry.Property(nameof(IPerteneceATenant.TenantId));

        if (entry.State == EntityState.Added)
        {
            if ((Guid)propiedad.CurrentValue! == Guid.Empty)
            {
                propiedad.CurrentValue = actual;
            }
        }
        else if ((Guid)propiedad.OriginalValue! != actual)
        {
            throw new TenantNoAutorizadoException("La entidad pertenece a otro tenant.");
        }

        if ((Guid)propiedad.CurrentValue! != actual)
        {
            throw new TenantNoAutorizadoException("No se puede guardar una entidad de otro tenant.");
        }
    }
}

public sealed class TenantNoAutorizadoException(string mensaje) : Exception(mensaje);
