namespace Prestamos.Application.Auth;

public sealed record UsuarioDto(Guid Id, string Email, string Nombre, string Rol, Guid TenantId, string TenantNombre);

public sealed record Sesion(
    string AccessToken,
    DateTimeOffset ExpiraEn,
    UsuarioDto Usuario,
    string RefreshToken,
    DateTimeOffset RefreshExpiraEn);

public interface IServicioAutenticacion
{
    Task<Sesion> RegistrarAsync(RegistrarCommand datos, CancellationToken ct);

    Task<Sesion> IniciarSesionAsync(string email, string password, CancellationToken ct);

    Task<Sesion> RefrescarAsync(string? refreshToken, CancellationToken ct);

    Task CerrarSesionAsync(string? refreshToken, CancellationToken ct);

    Task<UsuarioDto> ObtenerUsuarioAsync(Guid usuarioId, CancellationToken ct);
}
