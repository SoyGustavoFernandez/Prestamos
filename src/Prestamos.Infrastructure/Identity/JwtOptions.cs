namespace Prestamos.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string Seccion = "Jwt";

    public string Issuer { get; set; } = "prestamos";

    public string Audience { get; set; } = "prestamos-web";

    /// <summary>Secreto HS256 (≥ 32 bytes). En producción viene de Key Vault.</summary>
    public string Key { get; set; } = string.Empty;

    public int AccessTokenMinutos { get; set; } = 15;

    public int RefreshTokenDias { get; set; } = 14;
}

public static class Claims
{
    public const string UsuarioId = "sub";
    public const string TenantId = "tenant_id";
    public const string Rol = "rol";
}
