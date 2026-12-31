using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Infrastructure.Correo;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Infrastructure.Identity;

/// <summary>Espera mínima entre correos a una misma cuenta, para que nadie le llene la bandeja.</summary>
internal sealed class EnviosRecientes
{
    private static readonly TimeSpan Espera = TimeSpan.FromMinutes(2);
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _envios = new();

    public bool Reservar(Guid usuarioId, DateTimeOffset ahora)
    {
        foreach (var viejo in _envios.Where(x => ahora - x.Value >= Espera).ToList())
        {
            _envios.TryRemove(viejo);
        }

        return _envios.TryAdd(usuarioId, ahora);
    }
}

/// <summary>
/// El enlace no se guarda: va firmado e incluye en la firma la contraseña actual y el sello de seguridad,
/// así que sirve una sola vez y deja de valer si la cuenta cambia.
/// </summary>
internal sealed class ServicioRecuperacion(
    PrestamosDbContext db,
    UserManager<Usuario> usuarios,
    ITenantActual tenantActual,
    IOptions<JwtOptions> jwt,
    IConfiguration configuration,
    IEnviadorCorreo correo,
    IColaCorreo cola,
    EnviosRecientes recientes,
    TimeProvider reloj) : IServicioRecuperacion
{
    private static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(30);

    /// <summary>La dirección del enlace sale de la configuración, nunca de la cabecera Host de la petición.</summary>
    private Uri? UrlPublica =>
        Uri.TryCreate(configuration["App:UrlPublica"], UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || url.IsLoopback)
            ? url
            : null;

    public bool Disponible =>
        configuration.GetValue("Auth:PasswordEnabled", true) && correo.Configurado && UrlPublica is not null;

    public async Task SolicitarAsync(string email, CancellationToken ct)
    {
        if (!Disponible || await usuarios.FindByEmailAsync(email.Trim()) is not { } usuario)
        {
            return;
        }

        var ahora = reloj.GetUtcNow();
        if (!recientes.Reservar(usuario.Id, ahora))
        {
            return;
        }

        // El token va en el fragmento: el navegador no lo envía al servidor ni queda en sus registros.
        var enlace = new Uri(UrlPublica!, "/restablecer#" + CrearToken(usuario, ahora.Add(Vigencia)));
        cola.Encolar(new CorreoSaliente(
            usuario.Email!,
            "Restablezca su contraseña",
            $"""
            Hola {usuario.Nombre}:

            Para poner una contraseña nueva abra este enlace (vence en 30 minutos y sirve una sola vez):

            {enlace}

            Si usted no lo pidió, ignore este mensaje: su contraseña no cambia.
            """,
            PlantillaCorreo.RestablecerPassword(usuario.Nombre, enlace)));
    }

    public async Task RestablecerAsync(string token, string password, CancellationToken ct)
    {
        var id = LeerUsuario(token) ?? throw EnlaceInvalido();

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // Un enlace, un uso: dos peticiones simultáneas sobre la misma cuenta pasan de una en una.
        var resultado = new SqlParameter("@r", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @r = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000",
            [resultado, new SqlParameter("@recurso", $"login:{id:N}")],
            ct);

        var usuario = (int)resultado.Value >= 0 ? await usuarios.FindByIdAsync(id.ToString()) : null;
        if (usuario is null || !Valido(token, usuario))
        {
            throw EnlaceInvalido();
        }

        tenantActual.Establecer(usuario.TenantId, usuario.Id);
        usuario.PasswordHash = usuarios.PasswordHasher.HashPassword(usuario, password);
        usuario.SecurityStamp = Guid.NewGuid().ToString();
        usuario.EmailConfirmed = true;
        usuario.AccessFailedCount = 0;
        usuario.LockoutEnd = null;
        if (!(await usuarios.UpdateAsync(usuario)).Succeeded)
        {
            throw EnlaceInvalido();
        }

        // Quien tuviera acceso con la contraseña anterior lo pierde.
        var ahora = reloj.GetUtcNow();
        await db.RefreshTokens.Where(x => x.UsuarioId == usuario.Id && x.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadoEn, ahora), ct);
        await db.TokensApi.Where(x => x.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadoEn, ahora), ct);
        await transaccion.CommitAsync(ct);
    }

    private string CrearToken(Usuario usuario, DateTimeOffset expira)
    {
        var datos = new byte[24];
        usuario.Id.TryWriteBytes(datos);
        BinaryPrimitives.WriteInt64BigEndian(datos.AsSpan(16), expira.ToUnixTimeSeconds());
        return $"{Base64UrlEncoder.Encode(datos)}.{Base64UrlEncoder.Encode(Firmar(datos, usuario))}";
    }

    private static Guid? LeerUsuario(string token) =>
        Partes(token) is { } p ? new Guid(p.Datos.AsSpan(0, 16)) : null;

    private bool Valido(string token, Usuario usuario)
    {
        if (Partes(token) is not { } p)
        {
            return false;
        }

        var expira = BinaryPrimitives.ReadInt64BigEndian(p.Datos.AsSpan(16));
        return reloj.GetUtcNow().ToUnixTimeSeconds() <= expira
            && CryptographicOperations.FixedTimeEquals(p.Firma, Firmar(p.Datos, usuario));
    }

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

    private byte[] Firmar(byte[] datos, Usuario usuario)
    {
        // Clave derivada: un enlace nunca vale como token de sesión ni al revés.
        var clave = HMACSHA256.HashData(Encoding.UTF8.GetBytes(jwt.Value.Key), Encoding.UTF8.GetBytes("restablecer-password"));
        var estado = Encoding.UTF8.GetBytes($"{usuario.PasswordHash}|{usuario.SecurityStamp}");
        return HMACSHA256.HashData(clave, datos.Concat(estado).ToArray());
    }

    private static ApplicationError EnlaceInvalido() => ApplicationError.Conflicto(
        "enlace_invalido", "El enlace venció o ya se usó. Pida uno nuevo.");
}
