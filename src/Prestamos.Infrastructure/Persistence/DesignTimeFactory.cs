using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Prestamos.Infrastructure.Persistence;

/// <summary>Solo para `dotnet ef`. Generar migraciones no abre conexión.</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<PrestamosDbContext>
{
    public PrestamosDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PrestamosDbContext>()
            .UseSqlServer("Server=localhost,14333;Database=Prestamos;Integrated Security=false")
            .Options;
        return new PrestamosDbContext(options, new TenantActual(), TimeProvider.System);
    }
}
