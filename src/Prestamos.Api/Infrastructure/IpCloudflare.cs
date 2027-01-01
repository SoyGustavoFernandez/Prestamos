using System.Net;

namespace Prestamos.Api.Infrastructure;

/// <summary>
/// Detrás de Cloudflare el proxy ve la IP de un servidor de Cloudflare, distinta en cada petición: el límite de
/// intentos no frenaría. `CF-Connecting-IP` trae la del usuario y solo se acepta si la conexión llega desde
/// Cloudflare, así que quien llame directo al origen no puede falsificarla.
/// </summary>
internal static class IpCloudflare
{
    private const string Cabecera = "CF-Connecting-IP";

    // https://www.cloudflare.com/ips-v4 y ips-v6 (consultado el 31/12/2026).
    private static readonly System.Net.IPNetwork[] Redes = new[]
    {
        "173.245.48.0/20", "103.21.244.0/22", "103.22.200.0/22", "103.31.4.0/22", "141.101.64.0/18",
        "108.162.192.0/18", "190.93.240.0/20", "188.114.96.0/20", "197.234.240.0/22", "198.41.128.0/17",
        "162.158.0.0/15", "104.16.0.0/13", "104.24.0.0/14", "172.64.0.0/13", "131.0.72.0/22",
        "2400:cb00::/32", "2606:4700::/32", "2803:f800::/32", "2405:b500::/32", "2405:8100::/32",
        "2a06:98c0::/29", "2c0f:f248::/32",
    }.Select(System.Net.IPNetwork.Parse).ToArray();

    public static IApplicationBuilder UseIpDeCloudflare(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var origen = context.Connection.RemoteIpAddress;
        if (origen is not null && origen.IsIPv4MappedToIPv6)
        {
            origen = origen.MapToIPv4();
        }

        if (origen is not null
            && Redes.Any(r => r.Contains(origen))
            && IPAddress.TryParse(context.Request.Headers[Cabecera].ToString(), out var usuario))
        {
            context.Connection.RemoteIpAddress = usuario;
        }

        return next(context);
    });
}
