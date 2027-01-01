using Microsoft.Extensions.Configuration;

namespace Prestamos.Infrastructure.Correo;

internal static class DireccionPublica
{
    /// <summary>La dirección de los enlaces sale de la configuración, nunca de la cabecera Host de la petición.</summary>
    public static Uri? Leer(IConfiguration configuration) =>
        Uri.TryCreate(configuration["App:UrlPublica"], UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.IsLoopback)
            ? url
            : null;
}
