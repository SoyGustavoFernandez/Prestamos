using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Infrastructure.Identity;

internal sealed class ServicioAutenticacion(
    PrestamosDbContext db,
    UserManager<Usuario> usuarios,
    ITenantActual tenantActual,
    IEnumerable<ITenantInicializador> inicializadores,
    IOptions<JwtOptions> options,
    TimeProvider reloj) : IServicioAutenticacion
{
    /// <summary>Ventana en la que reutilizar un token recién rotado (dos pestañas) no revoca la sesión.</summary>
    private static readonly TimeSpan GraciaRotacion = TimeSpan.FromSeconds(30);

    private static readonly Usuario UsuarioFicticio = new();
    private static readonly string HashFicticio =
        new PasswordHasher<Usuario>().HashPassword(UsuarioFicticio, Guid.NewGuid().ToString());

    private readonly JwtOptions _jwt = options.Value;

    public async Task<Sesion> RegistrarAsync(RegistrarCommand datos, CancellationToken ct)
    {
        var email = datos.Email.Trim();
        if (await usuarios.FindByEmailAsync(email) is not null)
        {
            throw EmailEnUso();
        }

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        var tenant = new Tenant(datos.NombreNegocio);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(ct);

        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            Nombre = datos.Nombre.Trim(),
            TenantId = tenant.Id,
        };

        var resultado = await usuarios.CreateAsync(usuario, datos.Password);
        if (!resultado.Succeeded)
        {
            throw resultado.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")
                ? EmailEnUso()
                : new FluentValidation.ValidationException(resultado.Errors
                    .Select(e => new FluentValidation.Results.ValidationFailure("Email", e.Description)));
        }

        tenantActual.Establecer(tenant.Id, usuario.Id);
        foreach (var inicializador in inicializadores)
        {
            await inicializador.InicializarAsync(tenant, ct);
        }

        var sesion = CrearSesion(usuario, tenant, Guid.CreateVersion7());
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return sesion;
    }

    public async Task<Sesion> IniciarSesionAsync(string email, string password, CancellationToken ct)
    {
        var usuario = await usuarios.FindByEmailAsync(email.Trim());
        if (usuario is null)
        {
            // Mismo coste que con un usuario real, para no revelar qué correos existen.
            usuarios.PasswordHasher.VerifyHashedPassword(UsuarioFicticio, HashFicticio, password);
            throw CredencialesInvalidas();
        }

        if (await usuarios.IsLockedOutAsync(usuario))
        {
            throw CredencialesInvalidas();
        }

        if (!await usuarios.CheckPasswordAsync(usuario, password))
        {
            await usuarios.AccessFailedAsync(usuario);
            throw CredencialesInvalidas();
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);
        var tenant = await TenantActivoAsync(usuario.TenantId, ct);
        var sesion = CrearSesion(usuario, tenant, Guid.CreateVersion7());
        await db.SaveChangesAsync(ct);
        return sesion;
    }

    public async Task<Sesion> RefrescarAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw SesionInvalida();
        }

        var hash = Hash(refreshToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, ct)
            ?? throw SesionInvalida();
        var ahora = reloj.GetUtcNow();

        if (token.RevocadoEn is { } revocadoEn)
        {
            if (token.Rotado && ahora - revocadoEn > GraciaRotacion)
            {
                await RevocarFamiliaAsync(token.FamiliaId, ct);
            }

            throw SesionInvalida();
        }

        if (token.ExpiraEn <= ahora)
        {
            throw SesionInvalida();
        }

        var usuario = await usuarios.FindByIdAsync(token.UsuarioId.ToString()) ?? throw SesionInvalida();
        var tenant = await TenantActivoAsync(usuario.TenantId, ct);

        token.RevocadoEn = ahora;
        token.Rotado = true;
        var sesion = CrearSesion(usuario, tenant, token.FamiliaId);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw SesionInvalida();
        }

        return sesion;
    }

    public async Task CerrarSesionAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            return;
        }

        var hash = Hash(refreshToken);
        var familia = await db.RefreshTokens.Where(x => x.TokenHash == hash)
            .Select(x => (Guid?)x.FamiliaId)
            .SingleOrDefaultAsync(ct);
        if (familia is { } id)
        {
            await RevocarFamiliaAsync(id, ct);
        }
    }

    public async Task<UsuarioDto> ObtenerUsuarioAsync(Guid usuarioId, CancellationToken ct)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId.ToString()) ?? throw ApplicationError.NoEncontrado();
        return ADto(usuario, await TenantActivoAsync(usuario.TenantId, ct));
    }

    private static UsuarioDto ADto(Usuario u, Tenant t) =>
        new(u.Id, u.Email!, u.Nombre, u.Rol.ToString(), t.Id, t.Nombre);

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static ApplicationError EmailEnUso() =>
        ApplicationError.Conflicto("email_en_uso", "Ya existe una cuenta con ese correo.");

    private static ApplicationError CredencialesInvalidas() => new(
        TipoError.NoAutenticado,
        "credenciales_invalidas",
        "Correo o contraseña incorrectos, o cuenta bloqueada temporalmente.");

    private static ApplicationError SesionInvalida() =>
        new(TipoError.NoAutenticado, "sesion_invalida", "La sesión venció. Inicie sesión nuevamente.");

    private async Task<Tenant> TenantActivoAsync(Guid tenantId, CancellationToken ct)
    {
        var tenant = await db.Tenants.SingleAsync(x => x.Id == tenantId, ct);
        return tenant.Estado == EstadoTenant.Activo
            ? tenant
            : throw new ApplicationError(TipoError.Prohibido, "prohibido", "La cuenta está suspendida.");
    }

    private Task RevocarFamiliaAsync(Guid familiaId, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow();
        return db.RefreshTokens
            .Where(x => x.FamiliaId == familiaId && x.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadoEn, ahora), ct);
    }

    /// <summary>Añade el refresh token al contexto; quien llama guarda.</summary>
    private Sesion CrearSesion(Usuario usuario, Tenant tenant, Guid familiaId)
    {
        var ahora = reloj.GetUtcNow();
        var expira = ahora.AddMinutes(_jwt.AccessTokenMinutos);
        var accessToken = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = expira.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(Claims.UsuarioId, usuario.Id.ToString()),
                new Claim(Claims.TenantId, tenant.Id.ToString()),
                new Claim(Claims.Rol, usuario.Rol.ToString()),
            ]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Key)),
                SecurityAlgorithms.HmacSha256),
        });

        var refresh = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var refreshExpira = ahora.AddDays(_jwt.RefreshTokenDias);
        db.RefreshTokens.Add(new RefreshToken
        {
            UsuarioId = usuario.Id,
            FamiliaId = familiaId,
            TokenHash = Hash(refresh),
            CreadoEn = ahora,
            ExpiraEn = refreshExpira,
        });

        return new Sesion(accessToken, expira, ADto(usuario, tenant), refresh, refreshExpira);
    }
}
