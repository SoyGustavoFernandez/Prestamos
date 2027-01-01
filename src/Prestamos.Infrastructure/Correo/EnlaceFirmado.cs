using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Prestamos.Infrastructure.Correo;

/// <summary>
/// Token de los enlaces de correo: usuario + vencimiento, firmados junto con el estado actual de la cuenta.
/// No se guarda en base; deja de valer en cuanto ese estado cambia.
/// </summary>
internal static class EnlaceFirmado
{
    public static string Crear(Guid usuarioId, DateTimeOffset expira, string proposito, string estado, string claveMaestra)
    {
        var datos = new byte[24];
        usuarioId.TryWriteBytes(datos);
        BinaryPrimitives.WriteInt64BigEndian(datos.AsSpan(16), expira.ToUnixTimeSeconds());
        return $"{Base64UrlEncoder.Encode(datos)}.{Base64UrlEncoder.Encode(Firmar(datos, proposito, estado, claveMaestra))}";
    }

    public static Guid? Usuario(string token) => Partes(token) is { } p ? new Guid(p.Datos.AsSpan(0, 16)) : null;

    public static bool Valido(string token, DateTimeOffset ahora, string proposito, string estado, string claveMaestra) =>
        Partes(token) is { } p
        && ahora.ToUnixTimeSeconds() <= BinaryPrimitives.ReadInt64BigEndian(p.Datos.AsSpan(16))
        && CryptographicOperations.FixedTimeEquals(p.Firma, Firmar(p.Datos, proposito, estado, claveMaestra));

    private static (byte[] Datos, byte[] Firma)? Partes(string token)
    {
        var partes = token.Split('.');
        if (partes.Length != 2)
        {
            return null;
        }

        try
        {
            var datos = Base64UrlEncoder.DecodeBytes(partes[0]);
            return datos.Length == 24 ? (datos, Base64UrlEncoder.DecodeBytes(partes[1])) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static byte[] Firmar(byte[] datos, string proposito, string estado, string claveMaestra)
    {
        // Una clave por propósito: un enlace nunca vale para otra cosa ni como token de sesión.
        var clave = HMACSHA256.HashData(Encoding.UTF8.GetBytes(claveMaestra), Encoding.UTF8.GetBytes(proposito));
        return HMACSHA256.HashData(clave, datos.Concat(Encoding.UTF8.GetBytes(estado)).ToArray());
    }
}
