using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;

namespace Prestamos.Api.IntegrationTests;

/// <summary>Un SQL Server real (Testcontainers) y la API completa. Compartido por la colección "api".</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public ApiFactory Factory { get; private set; } = null!;

    public string CadenaConexion(string baseDeDatos) =>
        new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = baseDeDatos,
        }.ConnectionString;

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        Factory = new ApiFactory(CadenaConexion("PrestamosApi"));
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _sql.DisposeAsync();
    }
}

public sealed class ApiFactory(string cadenaConexion, int limiteAuth = 1000) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Prestamos", cadenaConexion);
        builder.UseSetting("Jwt:Key", "clave-solo-para-pruebas-automatizadas-0123456789");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("RateLimiting:AuthPorMinuto", limiteAuth.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
