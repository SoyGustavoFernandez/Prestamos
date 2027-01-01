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

public sealed class ApiFactory(
    string cadenaConexion, int limiteAuth = 1000, bool semilla = false, string? storageLocal = null, string? azurite = null,
    int limiteResumen = 1000, int limiteSesion = 1000, int limiteArchivos = 1000, int limiteNegocio = 100_000)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Prestamos", cadenaConexion);
        builder.UseSetting("Jwt:Key", "clave-solo-para-pruebas-automatizadas-0123456789");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        // Las pruebas que la necesitan la activan.
        builder.UseSetting("Auth:VerificarCorreo", "false");
        builder.UseSetting("Seed:Enabled", semilla ? "true" : "false");
        builder.UseSetting("RateLimiting:AuthPorMinuto", limiteAuth.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:ResumenPorMinuto", limiteResumen.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:SesionPorMinuto", limiteSesion.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:ArchivosPorMinuto", limiteArchivos.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:NegocioPorMinuto", limiteNegocio.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Storage:Provider", azurite is null ? "Local" : "AzureBlob");
        builder.UseSetting("Storage:ConnectionString", azurite ?? string.Empty);
        builder.UseSetting("Storage:Container", "prestamos-pruebas");
        builder.UseSetting("Storage:LocalPath", storageLocal ?? Path.Combine(Path.GetTempPath(), "prestamos-pruebas-archivos"));
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
