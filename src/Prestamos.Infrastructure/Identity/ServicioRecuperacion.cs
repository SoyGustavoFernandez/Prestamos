using System.Collections.Concurrent;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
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

    private const string Proposito = "restablecer-password";

    private Uri? UrlPublica => DireccionPublica.Leer(configuration);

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
        var enlace = new Uri(UrlPublica!, "/restablecer#" + EnlaceFirmado.Crear(usuario.Id, ahora.Add(Vigencia), Proposito, Estado(usuario), jwt.Value.Key));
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
        var id = EnlaceFirmado.Usuario(token) ?? throw EnlaceInvalido();

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // Un enlace, un uso: dos peticiones simultáneas sobre la misma cuenta pasan de una en una.
        var resultado = new SqlParameter("@r", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @r = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000",
            [resultado, new SqlParameter("@recurso", $"login:{id:N}")],
            ct);

        var usuario = (int)resultado.Value >= 0 ? await usuarios.FindByIdAsync(id.ToString()) : null;
        if (usuario is null || !EnlaceFirmado.Valido(token, reloj.GetUtcNow(), Proposito, Estado(usuario), jwt.Value.Key))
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

    private static string Estado(Usuario usuario) => $"{usuario.PasswordHash}|{usuario.SecurityStamp}";

    private static ApplicationError EnlaceInvalido() => ApplicationError.Conflicto(
        "enlace_invalido", "El enlace venció o ya se usó. Pida uno nuevo.");
}
