using System.Text.RegularExpressions;
using Azure.Storage.Blobs;
using Testcontainers.Azurite;

namespace Prestamos.Api.IntegrationTests;

/// <summary>La configuración de almacenamiento de `docker-compose.yml` debe funcionar contra Azurite real.</summary>
public partial class ComposeTests : IAsyncLifetime
{
    private readonly AzuriteContainer _azurite = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest")
        .WithCommand("--skipApiVersionCheck")
        .Build();

    public Task InitializeAsync() => _azurite.StartAsync();

    public Task DisposeAsync() => _azurite.DisposeAsync().AsTask();

    [Fact]
    public async Task La_cadena_de_almacenamiento_del_compose_es_aceptada_por_Azurite()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(carpeta.FullName, "docker-compose.yml")))
        {
            carpeta = carpeta.Parent!;
        }

        var compose = await File.ReadAllTextAsync(Path.Combine(carpeta.FullName, "docker-compose.yml"));
        var cadena = Cadena().Match(compose).Groups[1].Value;
        cadena = cadena.Replace("http://azurite:10000", $"http://{_azurite.Hostname}:{_azurite.GetMappedPublicPort(10000)}");

        var contenedor = new BlobContainerClient(cadena, "compose");

        await contenedor.CreateAsync();
        (await contenedor.ExistsAsync()).Value.Should().BeTrue();
    }

    [GeneratedRegex("Storage__ConnectionString: \"([^\"]+)\"")]
    private static partial Regex Cadena();
}
