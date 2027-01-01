using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Prestamos.Application.Auth;
using Prestamos.Infrastructure.Correo;

namespace Prestamos.Infrastructure.Identity;

/// <summary>Confirmación del correo de las cuentas con contraseña. Solo se exige si el ambiente puede enviar correos.</summary>
internal sealed class VerificacionCorreo(
    IConfiguration configuration,
    IOptions<JwtOptions> jwt,
    IEnviadorCorreo correo,
    IColaCorreo cola,
    EnviosRecientes recientes,
    TimeProvider reloj)
{
    private const string Proposito = "verificar-correo";
    private static readonly TimeSpan Vigencia = TimeSpan.FromHours(24);

    public bool Activa =>
        configuration.GetValue("Auth:VerificarCorreo", true)
        && correo.Configurado
        && DireccionPublica.Leer(configuration) is not null;

    public void Enviar(Usuario usuario)
    {
        var ahora = reloj.GetUtcNow();
        if (DireccionPublica.Leer(configuration) is not { } url || !recientes.Reservar(usuario.Id, ahora))
        {
            return;
        }

        var token = EnlaceFirmado.Crear(usuario.Id, ahora.Add(Vigencia), Proposito, Estado(usuario), jwt.Value.Key);
        var enlace = new Uri(url, "/verificar#" + token);
        cola.Encolar(new CorreoSaliente(
            usuario.Email!,
            "Confirme su correo",
            $"""
            Hola {usuario.Nombre}:

            Para activar su cuenta abra este enlace (vence en 24 horas):

            {enlace}

            Si usted no creó la cuenta, ignore este mensaje.
            """,
            PlantillaCorreo.Accion("Confirme su correo", usuario.Nombre, "Pulse el botón para activar su cuenta.",
                "Confirmar correo", enlace, "El enlace vence en 24 horas.",
                "Si usted no creó la cuenta, ignore este mensaje.")));
    }

    public bool Valido(string token, Usuario usuario) =>
        EnlaceFirmado.Valido(token, reloj.GetUtcNow(), Proposito, Estado(usuario), jwt.Value.Key);

    private static string Estado(Usuario usuario) => $"{usuario.Email}|{usuario.SecurityStamp}";
}
