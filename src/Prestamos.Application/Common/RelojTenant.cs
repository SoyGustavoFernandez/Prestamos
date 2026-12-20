namespace Prestamos.Application.Common;

public static class RelojTenant
{
    public const string ZonaPorDefecto = "America/Lima";

    /// <summary>"Hoy" en la zona horaria del tenant (RN-07).</summary>
    public static DateOnly HoyEn(this TimeProvider reloj, string zonaIana)
    {
        var zona = TimeZoneInfo.FindSystemTimeZoneById(zonaIana);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), zona).DateTime);
    }
}
