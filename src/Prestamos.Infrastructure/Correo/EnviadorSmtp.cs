using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;
using Prestamos.Application.Auth;

namespace Prestamos.Infrastructure.Correo;

/// <summary>Envío por SMTP (Gmail u otro proveedor), siempre cifrado. Sección de configuración `Correo`.</summary>
internal sealed class EnviadorSmtp(IConfiguration configuration) : IEnviadorCorreo
{
    public bool Configurado =>
        !string.IsNullOrWhiteSpace(configuration["Correo:Host"])
        && !string.IsNullOrWhiteSpace(Remitente);

    private string? Remitente =>
        string.IsNullOrWhiteSpace(configuration["Correo:Remitente"])
            ? configuration["Correo:Usuario"]
            : configuration["Correo:Remitente"];

    public async Task EnviarAsync(CorreoSaliente correo, CancellationToken ct)
    {
        var mensaje = new MimeMessage();
        mensaje.From.Add(new MailboxAddress("Kompila Préstamos", Remitente!));
        mensaje.To.Add(MailboxAddress.Parse(correo.Para));
        mensaje.Subject = correo.Asunto;
        var cuerpo = new BodyBuilder { TextBody = correo.Texto, HtmlBody = correo.Html };
        if (PlantillaCorreo.MuestraKompi(correo.Html))
        {
            cuerpo.LinkedResources.Add("kompi.png", PlantillaCorreo.Kompi, new ContentType("image", "png")).ContentId = PlantillaCorreo.IdKompi;
        }

        mensaje.Body = cuerpo.ToMessageBody();

        var puerto = configuration.GetValue("Correo:Puerto", 587);
        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(configuration["Correo:Host"]!, puerto,
            puerto == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        if (configuration["Correo:Usuario"] is { Length: > 0 } usuario)
        {
            // Google muestra la contraseña de aplicación en bloques separados por espacios.
            var clave = (configuration["Correo:Clave"] ?? string.Empty).Replace(" ", string.Empty);
            await smtp.AuthenticateAsync(usuario, clave, ct);
        }

        await smtp.SendAsync(new SendRequest(mensaje), ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
