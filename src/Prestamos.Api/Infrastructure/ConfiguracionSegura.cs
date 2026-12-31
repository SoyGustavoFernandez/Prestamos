namespace Prestamos.Api.Infrastructure;

/// <summary>
/// Fuera de `Development` (y `Testing`) la API no arranca con valores de desarrollo: claves publicadas en el
/// repositorio, datos semilla con contraseña conocida o cookie de refresco sin `Secure`.
/// </summary>
internal static class ConfiguracionSegura
{
    public static void Exigir(IConfiguration configuration, IHostEnvironment entorno)
    {
        if (entorno.IsDevelopment() || entorno.IsEnvironment("Testing"))
        {
            return;
        }

        var problemas = new List<string>();
        if (Contiene("Jwt:Key", "DEV-ONLY"))
        {
            problemas.Add("Jwt:Key es la clave de desarrollo.");
        }

        if (configuration.GetValue<bool>("Seed:Enabled"))
        {
            problemas.Add("Seed:Enabled crea cuentas demo con contraseña pública.");
        }

        if (!configuration.GetValue("Auth:RefreshCookieSecure", true))
        {
            problemas.Add("Auth:RefreshCookieSecure debe ser true.");
        }

        if (Contiene("ConnectionStrings:Prestamos", "Dev_Only_Passw0rd"))
        {
            problemas.Add("ConnectionStrings:Prestamos usa la contraseña de desarrollo.");
        }

        if (Contiene("Storage:ConnectionString", "devstoreaccount1")
            || Contiene("Storage:ConnectionString", "UseDevelopmentStorage"))
        {
            problemas.Add("Storage:ConnectionString apunta al emulador.");
        }

        if (!configuration.GetValue("Auth:PasswordEnabled", true)
            && string.IsNullOrWhiteSpace(configuration["Auth:Google:ClientId"]))
        {
            problemas.Add("Auth:Google:ClientId es obligatorio con Auth:PasswordEnabled=false: nadie podría entrar.");
        }

        if (problemas.Count > 0)
        {
            throw new InvalidOperationException(
                $"Configuración no segura para {entorno.EnvironmentName}: {string.Join(' ', problemas)}");
        }

        bool Contiene(string clave, string texto) =>
            configuration[clave]?.Contains(texto, StringComparison.OrdinalIgnoreCase) == true;
    }
}
