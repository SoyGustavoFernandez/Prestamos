namespace Prestamos.Application.Auth;

public sealed record UsuarioDto(Guid Id, string Email, string Nombre, string Rol, Guid TenantId, string TenantNombre, bool EsDueno = false);

public sealed record Sesion(
    string AccessToken,
    DateTimeOffset ExpiraEn,
    UsuarioDto Usuario,
    string RefreshToken,
    DateTimeOffset RefreshExpiraEn);

/// <summary>Los únicos datos que se toman de Google (scopes `openid email profile`; la foto se descarta).</summary>
/// <param name="CorreoAutoritativo">Google administra el correo (Gmail o Workspace), no solo lo verificó alguna vez.</param>
public sealed record IdentidadGoogle(string Sub, string Email, string Nombre, bool CorreoAutoritativo);

public interface IVerificadorGoogle
{
    /// <summary>null si el token no es válido, no es para esta aplicación o el correo no está verificado.</summary>
    Task<IdentidadGoogle?> VerificarAsync(string credential, CancellationToken ct);
}

public interface IServicioAutenticacion
{
    Task<Sesion> IniciarConGoogleAsync(IniciarConGoogleCommand datos, CancellationToken ct);

    /// <summary>null si la cuenta quedó pendiente de confirmar el correo.</summary>
    Task<Sesion?> RegistrarAsync(RegistrarCommand datos, CancellationToken ct);

    Task VerificarCorreoAsync(string token, CancellationToken ct);

    Task<Sesion> IniciarSesionAsync(string email, string password, CancellationToken ct);

    Task<Sesion> RefrescarAsync(string? refreshToken, CancellationToken ct);

    Task CerrarSesionAsync(string? refreshToken, CancellationToken ct);

    Task<UsuarioDto> ObtenerUsuarioAsync(Guid usuarioId, CancellationToken ct);
}
