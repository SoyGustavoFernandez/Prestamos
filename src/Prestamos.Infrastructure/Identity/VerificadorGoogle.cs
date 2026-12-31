using Google.Apis.Auth;
using Microsoft.Extensions.Configuration;
using Prestamos.Application.Auth;

namespace Prestamos.Infrastructure.Identity;

/// <summary>Valida firma, emisor, vigencia y destinatario del ID token. No hace falta el secreto del cliente.</summary>
internal sealed class VerificadorGoogle(IConfiguration configuration) : IVerificadorGoogle
{
    public async Task<IdentidadGoogle?> VerificarAsync(string credential, CancellationToken ct)
    {
        var clientId = configuration["Auth:Google:ClientId"];
        if (string.IsNullOrWhiteSpace(clientId))
        {
            return null;
        }

        try
        {
            var datos = await GoogleJsonWebSignature.ValidateAsync(
                credential, new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
            if (!datos.EmailVerified || string.IsNullOrWhiteSpace(datos.Email))
            {
                return null;
            }

            var autoritativo = datos.Email.EndsWith("@gmail.com", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrEmpty(datos.HostedDomain);
            return new IdentidadGoogle(datos.Subject, datos.Email, datos.Name ?? string.Empty, autoritativo);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
