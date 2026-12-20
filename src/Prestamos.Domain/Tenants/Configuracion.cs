using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;

namespace Prestamos.Domain.Tenants;

public sealed record DatosConfiguracion(
    IReadOnlyList<decimal> TasasDisponibles,
    decimal PasoRedondeo,
    string ZonaHoraria,
    int PeriodoProrrogaFechaLibreMeses,
    int DiasAvisoPrevio,
    string? PrestamistaNombre,
    string? PrestamistaDni,
    string? PrestamistaDireccion);

public sealed class ConfiguracionTenant : EntidadDeTenant
{
    public List<decimal> TasasDisponibles { get; private set; } = [0.10m, 0.15m, 0.20m];

    public decimal PasoRedondeo { get; private set; } = Dinero.Centimo;

    public string ZonaHoraria { get; private set; } = "America/Lima";

    public int PeriodoProrrogaFechaLibreMeses { get; private set; } = 1;

    public int DiasAvisoPrevio { get; private set; } = 1;

    public string? PrestamistaNombre { get; private set; }

    public string? PrestamistaDni { get; private set; }

    public string? PrestamistaDireccion { get; private set; }

    /// <summary>Último correlativo de préstamo; lo incrementa la infraestructura de forma atómica.</summary>
    public int UltimoNumeroPrestamo { get; private set; }

    public void Actualizar(DatosConfiguracion d)
    {
        var tasas = d.TasasDisponibles.Distinct().Order().ToList();
        if (tasas.Count is < 1 or > 10 || tasas.Any(t => t is <= 0 or > 10))
        {
            throw Invalida("Indique entre 1 y 10 tasas mayores a 0.");
        }

        if (!Cronograma.PasosValidos.Contains(d.PasoRedondeo))
        {
            throw Invalida("El paso de redondeo no es válido.");
        }

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(d.ZonaHoraria, out _))
        {
            throw Invalida("Zona horaria no válida.");
        }

        if (d.PeriodoProrrogaFechaLibreMeses is < 1 or > 12 || d.DiasAvisoPrevio is < 0 or > 30)
        {
            throw Invalida("Período de prórroga o días de aviso fuera de rango.");
        }

        TasasDisponibles = tasas;
        PasoRedondeo = d.PasoRedondeo;
        ZonaHoraria = d.ZonaHoraria;
        PeriodoProrrogaFechaLibreMeses = d.PeriodoProrrogaFechaLibreMeses;
        DiasAvisoPrevio = d.DiasAvisoPrevio;
        PrestamistaNombre = Vacio(d.PrestamistaNombre);
        PrestamistaDni = Vacio(d.PrestamistaDni);
        PrestamistaDireccion = Vacio(d.PrestamistaDireccion);
    }

    public void ExigirTasa(decimal tasa)
    {
        if (!TasasDisponibles.Contains(tasa))
        {
            throw new DomainException("tasa_no_disponible", "La tasa no está en la configuración.");
        }
    }

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static DomainException Invalida(string mensaje) => new("configuracion_invalida", mensaje);
}
