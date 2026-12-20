using Microsoft.EntityFrameworkCore;
using Prestamos.Domain.Common;
using Prestamos.Infrastructure;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Mecanismo genérico de aislamiento (RN-01), con una entidad solo de prueba.</summary>
[Collection("api")]
public class TenantIsolationTests(ApiFixture fixture)
{
    private sealed class Nota : EntidadDeTenant
    {
        public string Texto { get; set; } = string.Empty;
    }

    private sealed class ContextoPrueba(DbContextOptions<PrestamosDbContext> options, TenantActual tenant)
        : PrestamosDbContext(options, tenant, TimeProvider.System)
    {
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<Nota>();
            base.OnModelCreating(builder);
        }
    }

    private ContextoPrueba Contexto(Guid? tenantId)
    {
        var tenant = new TenantActual();
        if (tenantId is { } id)
        {
            tenant.Establecer(id, Guid.NewGuid());
        }

        var options = new DbContextOptionsBuilder<PrestamosDbContext>()
            .UseSqlServer(fixture.CadenaConexion("PrestamosAislamiento"))
            .Options;
        return new ContextoPrueba(options, tenant);
    }

    [Fact]
    public async Task Cada_tenant_solo_ve_y_modifica_lo_suyo()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        var nota = new Nota { Texto = "de A" };
        await using (var db = Contexto(a))
        {
            await db.Database.EnsureCreatedAsync();
            db.Add(nota);
            await db.SaveChangesAsync();
            nota.TenantId.Should().Be(a);
            nota.CreadoEn.Should().NotBe(default);
        }

        await using (var db = Contexto(b))
        {
            (await db.Set<Nota>().AnyAsync(x => x.Id == nota.Id)).Should().BeFalse();

            db.Update(nota);
            var modificar = () => db.SaveChangesAsync();
            await modificar.Should().ThrowAsync<TenantNoAutorizadoException>();
        }

        await using (var db = Contexto(b))
        {
            db.Remove(nota);
            var borrar = () => db.SaveChangesAsync();
            await borrar.Should().ThrowAsync<TenantNoAutorizadoException>();
        }

        await using (var db = Contexto(null))
        {
            (await db.Set<Nota>().AnyAsync()).Should().BeFalse();
            db.Add(new Nota());
            var sinTenant = () => db.SaveChangesAsync();
            await sinTenant.Should().ThrowAsync<TenantNoAutorizadoException>();
        }

        await using (var db = Contexto(a))
        {
            (await db.Set<Nota>().SingleAsync(x => x.Id == nota.Id)).Texto.Should().Be("de A");
        }
    }

    [Fact]
    public async Task No_se_puede_insertar_para_otro_tenant()
    {
        await using var origen = Contexto(Guid.NewGuid());
        await origen.Database.EnsureCreatedAsync();
        var nota = new Nota();
        origen.Add(nota);
        await origen.SaveChangesAsync();

        await using var otro = Contexto(Guid.NewGuid());
        otro.Add(nota);
        var accion = () => otro.SaveChangesAsync();

        await accion.Should().ThrowAsync<TenantNoAutorizadoException>();
    }
}
