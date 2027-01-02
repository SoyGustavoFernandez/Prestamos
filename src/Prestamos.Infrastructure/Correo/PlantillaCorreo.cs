using System.Net;

namespace Prestamos.Infrastructure.Correo;

/// <summary>
/// HTML de los correos con el estilo de la app. Los lectores de correo ignoran las hojas de estilo:
/// por eso va con tablas y estilos en línea, sin imágenes ni recursos externos.
/// </summary>
internal static class PlantillaCorreo
{
    public static string RestablecerPassword(string nombre, Uri enlace) =>
        Accion("Restablezca su contraseña", nombre, "Pulse el botón para poner una contraseña nueva.",
            "Cambiar contraseña", enlace, "El enlace vence en 30 minutos y sirve una sola vez.",
            "Si usted no lo pidió, ignore este mensaje: su contraseña no cambia.");

    /// <summary>Correo con un botón. Los textos son fijos del código; solo `nombre` y `enlace` vienen de fuera.</summary>
    public static string Accion(string titulo, string nombre, string intro, string boton, Uri enlace, string aviso, string pie)
    {
        var persona = WebUtility.HtmlEncode(nombre);
        var url = WebUtility.HtmlEncode(enlace.AbsoluteUri);
        return $"""
            <!doctype html>
            <html lang="es">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>{titulo}</title></head>
            <body style="margin:0;padding:0;background-color:#f4f6f5;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background-color:#f4f6f5;">
              <tr><td align="center" style="padding:24px 12px;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:480px;font-family:Inter,Segoe UI,Helvetica,Arial,sans-serif;color:#15211d;">
                  <tr><td style="background-color:#0d5c46;border-radius:18px 18px 0 0;padding:28px 28px 24px;color:#ffffff;">
                    <div style="font-size:20px;font-weight:700;">Kompila Préstamos</div>
                    <div style="font-size:24px;font-weight:700;line-height:1.2;padding-top:12px;">{titulo}</div>
                  </td></tr>
                  <tr><td style="background-color:#ffffff;border-radius:0 0 18px 18px;padding:28px;font-size:16px;line-height:1.5;">
                    <p style="margin:0 0 16px;">Hola {persona}:</p>
                    <p style="margin:0 0 24px;">{intro}</p>
                    <table role="presentation" cellpadding="0" cellspacing="0" align="center" style="margin:0 auto 24px;">
                      <tr><td align="center" style="background-color:#0d5c46;border-radius:10px;">
                        <a href="{url}" style="display:inline-block;padding:14px 28px;font-size:16px;font-weight:700;color:#ffffff;text-decoration:none;">{boton}</a>
                      </td></tr>
                    </table>
                    <p style="margin:0 0 20px;color:#52625c;font-size:14px;">{aviso}</p>
                    <p style="margin:0 0 6px;color:#52625c;font-size:13px;border-top:1px solid #dde4e1;padding-top:16px;">Si el botón no abre, copie esta dirección en su navegador:</p>
                    <p style="margin:0;font-size:12px;word-break:break-all;"><a href="{url}" style="color:#0d5c46;">{url}</a></p>
                  </td></tr>
                  <tr><td align="center" style="padding:16px 20px;color:#52625c;font-size:12px;line-height:1.5;">
                    {pie}
                  </td></tr>
                </table>
              </td></tr>
            </table>
            </body>
            </html>
            """;
    }
}
