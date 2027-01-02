using Microsoft.Extensions.Configuration;
using Prestamos.Application.Auth;

namespace Prestamos.Infrastructure.Correo;

internal static class CorreosPlan
{
    /// <summary>null si no hay dirección pública configurada para el enlace.</summary>
    public static CorreoSaliente? Crear(
        IConfiguration configuration, string para, string nombre, string asunto, string mensaje, string detalle)
    {
        if (DireccionPublica.Leer(configuration) is not { } url)
        {
            return null;
        }

        var planes = new Uri(url, "/planes");
        return new CorreoSaliente(
            para, asunto, $"Hola {nombre}:\n\n{mensaje}\n{detalle}\n\n{planes}",
            PlantillaCorreo.Accion(asunto, nombre, System.Net.WebUtility.HtmlEncode(mensaje), "Ver planes", planes,
                detalle, "Correo automático de Kompila Préstamos."));
    }
}
