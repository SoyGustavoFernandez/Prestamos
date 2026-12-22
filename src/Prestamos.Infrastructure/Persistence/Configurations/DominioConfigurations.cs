using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Prestamos.Domain.Auditoria;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Infrastructure.Persistence.Configurations;

internal sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.ToTable("Clientes");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nombres).HasMaxLength(100);
        b.Property(x => x.Apellidos).HasMaxLength(100);
        b.Property(x => x.Dni).HasMaxLength(8).IsUnicode(false);
        b.Property(x => x.Telefono).HasMaxLength(15).IsUnicode(false);
        b.Property(x => x.Direccion).HasMaxLength(250);
        b.Property(x => x.Referencia).HasMaxLength(250);
        b.Property(x => x.Notas).HasMaxLength(1000);
        b.Ignore(x => x.NombreCompleto);
        b.HasIndex(x => new { x.TenantId, x.Dni }).IsUnique().HasFilter("[Dni] IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.Apellidos, x.Nombres });
    }
}

internal sealed class PrestamoConfiguration : IEntityTypeConfiguration<Prestamo>
{
    public void Configure(EntityTypeBuilder<Prestamo> b)
    {
        b.ToTable("Prestamos");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Codigo).HasMaxLength(20).IsUnicode(false);
        b.Property(x => x.TasaInteres).HasPrecision(5, 4);
        b.Property(x => x.FormaPagoCapital).HasDefaultValue(FormaPagoCapital.Repartido);
        b.Property(x => x.Notas).HasMaxLength(1000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.Ignore(x => x.EstaVigente);
        b.Ignore(x => x.EsPagoUnico);
        b.Ignore(x => x.CuotasAbiertas);
        b.Ignore(x => x.CuotaMasAntigua);
        b.Ignore(x => x.SaldoPendiente);
        b.Ignore(x => x.CapitalPendiente);
        b.Ignore(x => x.InteresPendiente);
        b.Ignore(x => x.TotalPagado);
        b.Ignore(x => x.InteresCobrado);
        b.Ignore(x => x.InteresCondonado);
        b.Ignore(x => x.PuedeLiquidar);
        b.Ignore(x => x.ProximoVencimiento);
        b.Ignore(x => x.CuotasPagadas);
        b.Ignore(x => x.TotalCuotas);
        b.Ignore(x => x.TienePagosValidos);
        b.Ignore(x => x.PuedeProrrogar);
        b.Ignore(x => x.PuedeAnular);

        b.HasIndex(x => new { x.TenantId, x.Codigo }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Estado });
        b.HasIndex(x => new { x.TenantId, x.ClienteId });

        b.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Cuotas).WithOne().HasForeignKey(x => x.PrestamoId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Pagos).WithOne().HasForeignKey(x => x.PrestamoId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Eventos).WithOne().HasForeignKey(x => x.PrestamoId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Contrato).WithOne().HasForeignKey<Contrato>(x => x.PrestamoId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Cuotas).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Pagos).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Eventos).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CuotaConfiguration : IEntityTypeConfiguration<Cuota>
{
    public void Configure(EntityTypeBuilder<Cuota> b)
    {
        b.ToTable("Cuotas");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Ignore(x => x.EstaAbierta);
        b.Ignore(x => x.InteresPendiente);
        b.Ignore(x => x.CapitalPendiente);
        b.Ignore(x => x.Saldo);
        b.HasIndex(x => new { x.TenantId, x.Estado, x.FechaVencimiento });
        b.HasIndex(x => new { x.PrestamoId, x.Numero }).IsUnique();
    }
}

internal sealed class PagoConfiguration : IEntityTypeConfiguration<Pago>
{
    public void Configure(EntityTypeBuilder<Pago> b)
    {
        b.ToTable("Pagos");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nota).HasMaxLength(500);
        b.Ignore(x => x.InteresCondonado);
        b.Property(x => x.MotivoAnulacion).HasMaxLength(250);
        b.Property(x => x.IdempotencyHuella).HasMaxLength(64).IsUnicode(false);
        b.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
        b.HasIndex(x => new { x.TenantId, x.FechaPago });
        b.HasIndex(x => x.PrestamoId);
        b.HasMany(x => x.Aplicaciones).WithOne().HasForeignKey(x => x.PagoId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Aplicaciones).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class AplicacionPagoConfiguration : IEntityTypeConfiguration<AplicacionPago>
{
    public void Configure(EntityTypeBuilder<AplicacionPago> b)
    {
        b.ToTable("AplicacionesPago");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Cuota>().WithMany().HasForeignKey(x => x.CuotaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.CuotaId);
        b.HasIndex(x => x.PagoId);
    }
}

internal sealed class EventoPrestamoConfiguration : IEntityTypeConfiguration<EventoPrestamo>
{
    public void Configure(EntityTypeBuilder<EventoPrestamo> b)
    {
        b.ToTable("EventosPrestamo");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Descripcion).HasMaxLength(500);
        b.HasIndex(x => x.PrestamoId);
    }
}

internal sealed class ContratoConfiguration : IEntityTypeConfiguration<Contrato>
{
    public void Configure(EntityTypeBuilder<Contrato> b)
    {
        b.ToTable("Contratos");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.PdfGeneradoRuta).HasMaxLength(200);
        b.Property(x => x.ArchivoFirmadoRuta).HasMaxLength(200);
        b.Property(x => x.ArchivoFirmadoTipo).HasMaxLength(50);
    }
}

internal sealed class ConfiguracionTenantConfiguration : IEntityTypeConfiguration<ConfiguracionTenant>
{
    public void Configure(EntityTypeBuilder<ConfiguracionTenant> b)
    {
        b.ToTable("ConfiguracionesTenant");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.ZonaHoraria).HasMaxLength(64);
        b.Property(x => x.PrestamistaNombre).HasMaxLength(150);
        b.Property(x => x.PrestamistaDni).HasMaxLength(8).IsUnicode(false);
        b.Property(x => x.PrestamistaDireccion).HasMaxLength(250);
        b.Property(x => x.TasasDisponibles).HasMaxLength(200).HasConversion(
            v => string.Join(';', v.Select(t => t.ToString(CultureInfo.InvariantCulture))),
            s => s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(t => decimal.Parse(t, CultureInfo.InvariantCulture)).ToList(),
            new ValueComparer<List<decimal>>(
                (a, c) => a != null && c != null && a.SequenceEqual(c),
                v => v.Aggregate(0, (h, t) => HashCode.Combine(h, t)),
                v => v.ToList()));
        b.HasIndex(x => x.TenantId).IsUnique();
    }
}

internal sealed class PlantillaMensajeConfiguration : IEntityTypeConfiguration<PlantillaMensaje>
{
    public void Configure(EntityTypeBuilder<PlantillaMensaje> b)
    {
        b.ToTable("PlantillasMensaje");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Contenido).HasMaxLength(PlantillaMensaje.ContenidoMaximo);
        b.Ignore(x => x.EsPredeterminada);
        b.HasIndex(x => new { x.TenantId, x.Tipo }).IsUnique();
    }
}

internal sealed class PlantillaContratoConfiguration : IEntityTypeConfiguration<PlantillaContrato>
{
    public void Configure(EntityTypeBuilder<PlantillaContrato> b)
    {
        b.ToTable("PlantillasContrato");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.TenantId, x.Version }).IsUnique();
        b.HasIndex(x => new { x.TenantId, x.Activa });
    }
}

internal sealed class TokenApiConfiguration : IEntityTypeConfiguration<TokenApi>
{
    public void Configure(EntityTypeBuilder<TokenApi> b)
    {
        b.ToTable("TokensApi");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nombre).HasMaxLength(100);
        b.Property(x => x.Prefijo).HasMaxLength(16).IsUnicode(false);
        b.Property(x => x.Hash).HasMaxLength(64).IsUnicode(false);
        b.HasIndex(x => x.Hash).IsUnique();
    }
}

internal sealed class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> b)
    {
        b.ToTable("Auditoria");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Accion).HasMaxLength(64);
        b.Property(x => x.Entidad).HasMaxLength(64);
        b.HasIndex(x => new { x.TenantId, x.EntidadId });
        b.HasIndex(x => new { x.TenantId, x.CreadoEn });
    }
}
