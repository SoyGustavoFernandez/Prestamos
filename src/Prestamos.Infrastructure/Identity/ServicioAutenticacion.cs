using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Correo;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Infrastructure.Identity;

internal sealed class ServicioAutenticacion(
    PrestamosDbContext db,
    UserManager<Usuario> usuarios,
    ITenantActual tenantActual,
    IEnumerable<ITenantInicializador> inicializadores,
    IOptions<JwtOptions> options,
    TimeProvider reloj,
    IVerificadorGoogle google,
    VerificacionCorreo verificacion,
    CorreoBienvenida bienvenida,
    IConfiguration configuration) : IServicioAutenticacion
{
    /// <summary>Ventana en la que reutilizar un token recién rotado (dos pestañas) no revoca la sesión.</summary>
    private static readonly TimeSpan GraciaRotacion = TimeSpan.FromSeconds(30);

    private const string ProveedorGoogle = "Google";

    private static readonly Usuario UsuarioFicticio = new();
    private static readonly string HashFicticio =
        new PasswordHasher<Usuario>().HashPassword(UsuarioFicticio, Guid.NewGuid().ToString());

    private readonly JwtOptions _jwt = options.Value;

    public async Task<Sesion?> RegistrarAsync(RegistrarCommand datos, CancellationToken ct)
    {
        var email = datos.Email.Trim();
        if (await usuarios.FindByEmailAsync(email) is not null)
        {
            throw EmailEnUso();
        }

        var exigir = verificacion.Activa;
        Usuario? creado = null;
        var sesion = await CrearNegocioAsync(datos.NombreNegocio, email, datos.Nombre.Trim(),
            usuario =>
            {
                usuario.RequiereVerificacion = exigir;
                creado = usuario;
                return usuarios.CreateAsync(usuario, datos.Password);
            }, ct);
        if (!exigir)
        {
            return sesion;
        }

        // La cuenta queda creada, pero sin sesión hasta que confirme el correo.
        await db.RefreshTokens.Where(x => x.UsuarioId == creado!.Id).ExecuteDeleteAsync(ct);
        verificacion.Enviar(creado!);
        return null;
    }

    public async Task VerificarCorreoAsync(string token, CancellationToken ct)
    {
        var id = EnlaceFirmado.Usuario(token);
        var usuario = id is null ? null : await usuarios.FindByIdAsync(id.Value.ToString());
        if (usuario is null || !verificacion.Valido(token, usuario))
        {
            throw ApplicationError.Conflicto("enlace_invalido",
                "El enlace venció o no es válido. Ingrese con su correo y contraseña para recibir otro.");
        }

        if (!usuario.EmailConfirmed)
        {
            tenantActual.Establecer(usuario.TenantId, usuario.Id);
            var confirmados = await db.Users.Where(x => x.Id == usuario.Id && !x.EmailConfirmed)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailConfirmed, true), ct);
            // Dos aperturas simultáneas del enlace dan una sola bienvenida.
            if (confirmados == 1)
            {
                var negocio = await db.Tenants.Where(x => x.Id == usuario.TenantId).Select(x => x.Nombre).SingleAsync(ct);
                bienvenida.Enviar(usuario.Email!, usuario.Nombre, negocio);
            }
        }
    }

    public async Task<Sesion> IniciarConGoogleAsync(IniciarConGoogleCommand datos, CancellationToken ct)
    {
        var identidad = await google.VerificarAsync(datos.Credential, ct) ?? throw GoogleInvalido();
        var login = new UserLoginInfo(ProveedorGoogle, identidad.Sub, ProveedorGoogle);

        if (await usuarios.FindByLoginAsync(ProveedorGoogle, identidad.Sub) is { } conocido)
        {
            return await AbrirSesionAsync(conocido, ct);
        }

        if (await usuarios.FindByEmailAsync(identidad.Email) is { } existente)
        {
            return await VincularAsync(existente, login, identidad, ct);
        }

        if (string.IsNullOrWhiteSpace(datos.NombreNegocio))
        {
            throw ApplicationError.Conflicto("registro_requerido", "Indique el nombre de su negocio para crear la cuenta.");
        }

        var nombre = identidad.Nombre.Trim();
        if (nombre.Length < 2)
        {
            nombre = identidad.Email.Split('@')[0];
        }

        nombre = nombre[..Math.Min(nombre.Length, 100)];
        var negocio = datos.NombreNegocio.Trim();
        var sesion = await CrearNegocioAsync(negocio, identidad.Email, nombre,
            async usuario =>
            {
                usuario.EmailConfirmed = true;
                var creado = await usuarios.CreateAsync(usuario);
                return creado.Succeeded ? await usuarios.AddLoginAsync(usuario, login) : creado;
            }, ct);
        bienvenida.Enviar(identidad.Email, nombre, negocio);
        return sesion;
    }

    /// <summary>
    /// Une una cuenta creada con contraseña a su Google. El registro con contraseña no verificaba el correo, así que
    /// se retira todo acceso anterior: contraseña, sesiones y tokens de API.
    /// </summary>
    private async Task<Sesion> VincularAsync(
        Usuario usuario, UserLoginInfo login, IdentidadGoogle identidad, CancellationToken ct)
    {
        if (!identidad.CorreoAutoritativo || (await usuarios.GetLoginsAsync(usuario)).Count > 0)
        {
            throw ApplicationError.Conflicto("vinculacion_no_disponible",
                "Ya existe una cuenta con ese correo y no se puede vincular con esta cuenta de Google.");
        }

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        tenantActual.Establecer(usuario.TenantId, usuario.Id);

        usuario.PasswordHash = null;
        usuario.EmailConfirmed = true;
        usuario.SecurityStamp = Guid.NewGuid().ToString();
        if (!(await usuarios.AddLoginAsync(usuario, login)).Succeeded)
        {
            throw GoogleInvalido();
        }

        var ahora = reloj.GetUtcNow();
        await db.RefreshTokens.Where(x => x.UsuarioId == usuario.Id && x.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadoEn, ahora), ct);
        await db.TokensApi.Where(x => x.RevocadoEn == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevocadoEn, ahora), ct);

        var sesion = await AbrirSesionAsync(usuario, ct);
        await transaccion.CommitAsync(ct);
        return sesion;
    }

    private async Task<Sesion> AbrirSesionAsync(Usuario usuario, CancellationToken ct)
    {
        if (!usuario.Activo)
        {
            throw GoogleInvalido();
        }

        var tenant = await TenantActivoAsync(usuario.TenantId, ct);
        var sesion = CrearSesion(usuario, tenant, Guid.CreateVersion7());
        await db.SaveChangesAsync(ct);
        return sesion;
    }

    private async Task<Sesion> CrearNegocioAsync(string nombreNegocio, string email, string nombre,
        Func<Usuario, Task<IdentityResult>> crear, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);

        var tenant = new Tenant(nombreNegocio);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(ct);

        var usuario = new Usuario
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            Nombre = nombre,
            TenantId = tenant.Id,
            // Ambas altas exigen haberlos aceptado (validadores de registro y de Google).
            TerminosAceptadosEn = reloj.GetUtcNow(),
        };

        var resultado = await crear(usuario);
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
            VerificarEnVano(password);
            throw CredencialesInvalidas();
        }

        // Los intentos sobre una misma cuenta se atienden de uno en uno (también entre instancias): en paralelo,
        // todos verían la cuenta sin bloquear y los fallos se perderían por conflicto de concurrencia.
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        if (!await BloquearCuentaAsync(usuario.Id, ct))
        {
            throw CredencialesInvalidas();
        }

        await db.Entry(usuario).ReloadAsync(ct);
        if (await usuarios.IsLockedOutAsync(usuario))
        {
            VerificarEnVano(password);
            throw CredencialesInvalidas();
        }

        if (!await usuarios.CheckPasswordAsync(usuario, password))
        {
            await usuarios.AccessFailedAsync(usuario);
            await transaccion.CommitAsync(ct);
            throw CredencialesInvalidas();
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);
        if (!usuario.Activo)
        {
            await transaccion.CommitAsync(ct);
            throw CredencialesInvalidas();
        }

        // Solo después de acertar la contraseña, para no revelar el estado de cuentas ajenas.
        if (usuario.RequiereVerificacion && !usuario.EmailConfirmed)
        {
            await transaccion.CommitAsync(ct);
            verificacion.Enviar(usuario);
            throw new ApplicationError(TipoError.Prohibido, "correo_sin_verificar",
                "Falta confirmar su correo. Le enviamos un enlace; revise también la carpeta de spam.");
        }

        var tenant = await TenantActivoAsync(usuario.TenantId, ct);
        var sesion = CrearSesion(usuario, tenant, Guid.CreateVersion7());
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        return sesion;
    }

    /// <summary>Mismo coste que verificar una contraseña real, para no revelar qué correos existen.</summary>
    private void VerificarEnVano(string password) =>
        usuarios.PasswordHasher.VerifyHashedPassword(UsuarioFicticio, HashFicticio, password);

    /// <summary>Bloqueo de aplicación de SQL Server; se libera al terminar la transacción.</summary>
    private async Task<bool> BloquearCuentaAsync(Guid usuarioId, CancellationToken ct)
    {
        var resultado = new SqlParameter("@r", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @r = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000",
            [resultado, new SqlParameter("@recurso", $"login:{usuarioId:N}")],
            ct);
        return (int)resultado.Value >= 0;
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
        if (!usuario.Activo)
        {
            throw SesionInvalida();
        }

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

    private UsuarioDto ADto(Usuario u, Tenant t) =>
        new(u.Id, u.Email!, u.Nombre, u.Rol.ToString(), t.Id, t.Nombre,
            u.EmailConfirmed && string.Equals(u.Email, configuration["Owner:Email"]?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static ApplicationError EmailEnUso() =>
        ApplicationError.Conflicto("email_en_uso", "Ya existe una cuenta con ese correo.");

    private static ApplicationError CredencialesInvalidas() => new(
        TipoError.NoAutenticado,
        "credenciales_invalidas",
        "Correo o contraseña incorrectos, o cuenta bloqueada temporalmente.");

    private static ApplicationError GoogleInvalido() => new(
        TipoError.NoAutenticado, "google_invalido", "No se pudo verificar la cuenta de Google. Inténtelo nuevamente.");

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
