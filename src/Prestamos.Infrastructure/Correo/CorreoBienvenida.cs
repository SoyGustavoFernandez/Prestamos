using Microsoft.Extensions.Configuration;
using Prestamos.Application.Auth;

namespace Prestamos.Infrastructure.Correo;

/// <summary>Bienvenida a un negocio nuevo. Solo se envía a correos ya confirmados.</summary>
internal sealed class CorreoBienvenida(IConfiguration configuration, IEnviadorCorreo correo, IColaCorreo cola)
{
    private const string Asunto = "Le damos la bienvenida a Kompila Préstamos";

    private const string Consejo = "¿Quiere recibir sus cobros del día por correo? Active el resumen diario en Configuración.";

    private static readonly (string Nombre, string Detalle, string Monto)[] Pasos =
    [
        ("1. Registre a un cliente", "Basta con su nombre, apellidos y celular.", string.Empty),
        ("2. Cree su primer préstamo", "El sistema calcula las cuotas y prepara el contrato en PDF.", string.Empty),
        ("3. Cobre a tiempo", "El tablero le muestra a quién cobrar hoy y deja listo el mensaje de WhatsApp.", string.Empty),
    ];

    public void Enviar(string para, string nombre, string negocio)
    {
        if (correo.Configurado && DireccionPublica.Leer(configuration) is { } url)
        {
            cola.Encolar(Crear(para, nombre, negocio, url));
        }
    }

    internal static CorreoSaliente Crear(string para, string nombre, string negocio, Uri url)
    {
        var listo = $"La cuenta de {negocio} ya está lista.";
        var pasos = string.Join('\n', Pasos.Select(x => $"{x.Nombre}: {x.Detalle}"));
        return new CorreoSaliente(
            para, Asunto, $"Hola {nombre}:\n\n{listo}\n\nPara empezar:\n{pasos}\n\n{url}\n\n{Consejo}",
            PlantillaCorreo.Marco("Le damos la bienvenida",
                PlantillaCorreo.Parrafo($"Hola {nombre}:") + PlantillaCorreo.Parrafo(listo) + PlantillaCorreo.Lista("Para empezar:", Pasos),
                "Ingresar", url, Consejo, "Correo automático de Kompila Préstamos."));
    }
}
