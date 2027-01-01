using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Prestamos.Application.Abstractions;

namespace Prestamos.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string Seccion = "Storage";

    /// <summary>"Local" (disco) o "AzureBlob" (Azurite / Azure).</summary>
    public string Provider { get; set; } = "Local";

    public string LocalPath { get; set; } = ".local-storage";

    public string ConnectionString { get; set; } = string.Empty;

    public string Container { get; set; } = "prestamos";
}

internal static class RutaArchivo
{
    public static string Nueva(ITenantActual tenant, string extension)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
        if (extension.Length is 0 or > 5 || !extension.All(char.IsAsciiLetterOrDigit))
        {
            throw new ArgumentException("Extensión no válida.", nameof(extension));
        }

        return $"{id:N}/{Guid.NewGuid():N}.{extension.ToLowerInvariant()}";
    }

    public static bool EsDelTenant(ITenantActual tenant, string ruta) =>
        tenant.TenantId is { } id
        && ruta.StartsWith($"{id:N}/", StringComparison.Ordinal)
        && !ruta.Contains("..", StringComparison.Ordinal)
        && !ruta.Contains('\\');
}

internal sealed class AlmacenamientoLocal(ITenantActual tenant, StorageOptions options) : IAlmacenamientoArchivos
{
    public async Task<string> GuardarAsync(Stream contenido, string extension, string contentType, CancellationToken ct)
    {
        var ruta = RutaArchivo.Nueva(tenant, extension);
        var destino = Path.Combine(Path.GetFullPath(options.LocalPath), ruta);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        await using var archivo = new FileStream(destino, FileMode.CreateNew);
        await contenido.CopyToAsync(archivo, ct);
        return ruta;
    }

    public Task<Stream?> AbrirAsync(string ruta, CancellationToken ct)
    {
        var origen = Path.Combine(Path.GetFullPath(options.LocalPath), ruta);
        Stream? contenido = RutaArchivo.EsDelTenant(tenant, ruta) && File.Exists(origen) ? File.OpenRead(origen) : null;
        return Task.FromResult(contenido);
    }

    public Task EliminarDelTenantAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
        var carpeta = Path.Combine(Path.GetFullPath(options.LocalPath), id.ToString("N"));
        if (Directory.Exists(carpeta))
        {
            Directory.Delete(carpeta, recursive: true);
        }

        return Task.CompletedTask;
    }
}

internal sealed class AlmacenamientoBlob(ITenantActual tenant, BlobContainerClient contenedor) : IAlmacenamientoArchivos
{
    public async Task<string> GuardarAsync(Stream contenido, string extension, string contentType, CancellationToken ct)
    {
        var ruta = RutaArchivo.Nueva(tenant, extension);
        await contenedor.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);
        await contenedor.GetBlobClient(ruta).UploadAsync(
            contenido,
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } },
            ct);
        return ruta;
    }

    public async Task<Stream?> AbrirAsync(string ruta, CancellationToken ct)
    {
        if (!RutaArchivo.EsDelTenant(tenant, ruta))
        {
            return null;
        }

        var blob = contenedor.GetBlobClient(ruta);
        return await blob.ExistsAsync(ct) ? await blob.OpenReadAsync(cancellationToken: ct) : null;
    }

    public async Task EliminarDelTenantAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
        if (!await contenedor.ExistsAsync(ct))
        {
            return;
        }

        await foreach (var blob in contenedor.GetBlobsAsync(BlobTraits.None, BlobStates.None, $"{id:N}/", ct))
        {
            await contenedor.DeleteBlobIfExistsAsync(blob.Name, cancellationToken: ct);
        }
    }
}
