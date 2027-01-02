using System.Net;

namespace Prestamos.Infrastructure.Correo;

/// <summary>
/// HTML de los correos con el estilo de la app. Los lectores de correo ignoran las hojas de estilo:
/// por eso va con tablas y estilos en línea. La imagen de Kompi viaja dentro del correo, sin recursos externos.
/// </summary>
internal static class PlantillaCorreo
{
    /// <summary>Identificador con el que el HTML muestra a Kompi; `EnviadorSmtp` adjunta la imagen.</summary>
    public const string IdKompi = "kompi@kompila.pe";

    private static readonly Lazy<byte[]> Imagen = new(LeerKompi);

    public static byte[] Kompi => Imagen.Value;

    public static bool MuestraKompi(string? html) =>
        html?.Contains($"cid:{IdKompi}", StringComparison.Ordinal) == true;

    public static string RestablecerPassword(string nombre, Uri enlace) =>
        Accion("Elija una nueva contraseña", nombre, "Pulse el botón para poner una contraseña nueva.",
            "Cambiar contraseña", enlace, "El enlace vence en 30 minutos y sirve una sola vez.",
            "Si usted no lo pidió, ignore este mensaje: su contraseña no cambia.");

    /// <summary>Correo con saludo y un botón. `intro` es HTML; los demás textos se codifican.</summary>
    public static string Accion(string titulo, string nombre, string intro, string boton, Uri enlace, string aviso, string pie) =>
        Marco(titulo, Parrafo($"Hola {nombre}:") + $"""<p style="margin:0 0 14px;">{intro}</p>""", boton, enlace, aviso, pie);

    public static string Parrafo(string texto) =>
        $"""<p style="margin:0 0 14px;">{WebUtility.HtmlEncode(texto)}</p>""";

    /// <summary>Título y una fila por cobro: cliente y cuota a la izquierda, monto a la derecha.</summary>
    public static string Lista(string titulo, IEnumerable<(string Nombre, string Detalle, string Monto)> filas) =>
        $"""<p style="margin:14px 0 8px;font-weight:700;">{WebUtility.HtmlEncode(titulo)}</p><table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:0 0 12px;font-size:15px;line-height:21px;">{string.Concat(filas.Select(Fila))}</table>""";

    public static string Marco(string titulo, string cuerpo, string boton, Uri enlace, string aviso, string pie)
    {
        var url = WebUtility.HtmlEncode(enlace.AbsoluteUri);
        var encabezado = WebUtility.HtmlEncode(titulo);
        return $"""
            <!doctype html>
            <html lang="es">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{encabezado}</title></head>
            <body style="margin:0;padding:0;background-color:#f1f6f4;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:#f1f6f4;">
              <tr><td align="center" style="padding:24px 12px;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background-color:#ffffff;border-radius:16px;font-family:Inter,Segoe UI,Helvetica,Arial,sans-serif;color:#15211d;">
                  <tr><td style="background-color:#0d5c46;border-radius:16px 16px 0 0;padding:16px 28px;color:#ffffff;font-size:18px;font-weight:700;">Kompila Préstamos</td></tr>
                  <tr><td style="background-color:#e2f3ec;padding:0 16px 0 28px;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0">
                      <tr>
                        <td valign="middle" style="padding:24px 12px 24px 0;font-size:26px;line-height:32px;font-weight:700;">{encabezado}</td>
                        <td valign="bottom" align="right" width="128" style="padding-top:18px;"><img src="cid:{IdKompi}" width="128" height="146" alt="Kompi, la mascota de Kompila" style="display:block;border:0;"></td>
                      </tr>
                    </table>
                  </td></tr>
                  <tr><td style="padding:28px 28px 12px;font-size:16px;line-height:25px;">{cuerpo}</td></tr>
                  <tr><td style="padding:8px 28px 24px;">
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0">
                      <tr><td align="center" style="background-color:#0d5c46;border-radius:10px;">
                        <a href="{url}" style="display:block;padding:15px 24px;font-size:17px;font-weight:700;color:#ffffff;text-decoration:none;">{boton}</a>
                      </td></tr>
                    </table>
                  </td></tr>
                  <tr><td style="padding:0 28px 14px;color:#52625c;font-size:14px;line-height:21px;word-break:break-word;">
                    <p style="margin:0 0 14px;">{WebUtility.HtmlEncode(aviso)}</p>
                    <p style="margin:0 0 14px;">{WebUtility.HtmlEncode(pie)}</p>
                    <p style="margin:0 0 14px;">Si el botón no abre, copie esta dirección en su navegador:<br>{url}</p>
                  </td></tr>
                  <tr><td style="border-top:1px solid #dde4e1;padding:18px 28px;color:#52625c;font-size:13px;line-height:20px;">Kompila Préstamos, desarrollado por <a href="https://kompila.pe" style="color:#0d5c46;font-weight:700;text-decoration:none;">Kompila</a></td></tr>
                </table>
              </td></tr>
            </table>
            </body>
            </html>
            """;
    }

    private static string Fila((string Nombre, string Detalle, string Monto) fila) =>
        $"""<tr><td valign="top" style="border-top:1px solid #dde4e1;padding:10px 12px 10px 0;word-break:break-word;"><strong>{WebUtility.HtmlEncode(fila.Nombre)}</strong><br><span style="font-size:13px;color:#52625c;">{WebUtility.HtmlEncode(fila.Detalle)}</span></td><td valign="top" align="right" style="border-top:1px solid #dde4e1;padding:10px 0;white-space:nowrap;"><strong>{WebUtility.HtmlEncode(fila.Monto)}</strong></td></tr>""";

    private static byte[] LeerKompi()
    {
        var tipo = typeof(PlantillaCorreo);
        using var origen = tipo.Assembly.GetManifestResourceStream(tipo, "kompi.png")!;
        using var memoria = new MemoryStream();
        origen.CopyTo(memoria);
        return memoria.ToArray();
    }
}
