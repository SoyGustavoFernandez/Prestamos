using Microsoft.AspNetCore.Identity;

namespace Prestamos.Infrastructure.Identity;

public enum RolUsuario
{
    Administrador,
    Cobrador,
}

/// <summary>
/// No lleva filtro global de tenant: se busca por correo antes de autenticar. Ningún endpoint lista usuarios.
/// </summary>
public sealed class Usuario : IdentityUser<Guid>
{
    public Guid TenantId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public RolUsuario Rol { get; set; } = RolUsuario.Administrador;

    /// <summary>No puede entrar con contraseña hasta confirmar el correo. Las cuentas anteriores quedan en false.</summary>
    public bool RequiereVerificacion { get; set; }

    public DateTimeOffset? TerminosAceptadosEn { get; set; }

    /// <summary>false: el propietario le quitó el acceso.</summary>
    public bool Activo { get; set; } = true;
}

public sealed class RefreshToken
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UsuarioId { get; set; }

    public Guid FamiliaId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset CreadoEn { get; set; }

    public DateTimeOffset ExpiraEn { get; set; }

    public DateTimeOffset? RevocadoEn { get; set; }

    /// <summary>true si se revocó al rotarlo (no por logout ni por reutilización).</summary>
    public bool Rotado { get; set; }
}
