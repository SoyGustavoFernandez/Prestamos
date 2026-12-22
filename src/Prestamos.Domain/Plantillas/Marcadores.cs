using System.Text.RegularExpressions;

namespace Prestamos.Domain.Plantillas;

/// <summary>Marcadores `{{...}}` de mensajes (RN-12) y contratos (RN-11).</summary>
public static partial class Marcadores
{
    public const string Cronograma = "Cronograma";

    public const int CronogramaMaximo = 3;

    public static readonly IReadOnlySet<string> Mensaje = new HashSet<string>
    {
        "Cliente.Nombre", "Cuota.Monto", "Cuota.Saldo", "Cuota.Fecha", "Cuota.Numero",
        "Prestamo.NumeroCuotas", "Prestamo.SaldoTotal", "DiasAtraso",
    };

    public static readonly IReadOnlyList<(string Marcador, string Descripcion)> Contrato =
    [
        ("Cliente.Nombre", "Nombres y apellidos del cliente"),
        ("Cliente.DNI", "DNI del cliente"),
        ("Cliente.Direccion", "Dirección del cliente"),
        ("Prestamo.Capital", "Capital prestado"),
        ("Prestamo.CapitalEnLetras", "Capital escrito en letras"),
        ("Prestamo.Total", "Total a devolver"),
        ("Prestamo.TasaInteres", "Tasa de interés"),
        ("Prestamo.Modalidad", "Modalidad de pago"),
        ("Prestamo.NumeroCuotas", "Número de cuotas"),
        ("Prestamo.MontoCuota", "Monto de cada cuota"),
        ("Prestamo.FechaEntrega", "Fecha de entrega del dinero"),
        ("Prestamo.FechaPrimeraCuota", "Fecha de la primera cuota"),
        ("Prestamo.FechaUltimaCuota", "Fecha de la última cuota"),
        ("Prestamista.Nombre", "Nombre del prestamista"),
        ("Prestamista.DNI", "DNI del prestamista"),
        ("Fecha.Hoy", "Fecha de generación"),
        (Cronograma, "Tabla de cuotas (en una línea propia)"),
    ];

    public static readonly IReadOnlySet<string> NombresContrato = Contrato.Select(m => m.Marcador).ToHashSet();

    public static IEnumerable<string> Desconocidos(string plantilla, IReadOnlySet<string> permitidos) =>
        Patron().Matches(plantilla).Select(m => m.Groups[1].Value.Trim()).Where(n => !permitidos.Contains(n)).Distinct();

    public static int Veces(string plantilla, string marcador) =>
        Patron().Matches(plantilla).Count(m => m.Groups[1].Value.Trim() == marcador);

    /// <summary>Una sola pasada: el texto sustituido no se vuelve a interpretar.</summary>
    public static string Reemplazar(string plantilla, IReadOnlyDictionary<string, string> valores) =>
        Patron().Replace(plantilla, m => valores.TryGetValue(m.Groups[1].Value.Trim(), out var v) ? v : m.Value);

    [GeneratedRegex(@"\{\{([^{}]*)\}\}")]
    private static partial Regex Patron();
}
