using Prestamos.Domain.Common;

namespace Prestamos.Domain.Prestamos;

public sealed record CondicionesPrestamo(
    decimal Capital,
    TipoInteres TipoInteres,
    decimal? TasaInteres,
    decimal? TotalManual,
    Modalidad Modalidad,
    ReglaMensual? ReglaMensual,
    int? DiaPagoMensual,
    int NumeroCuotas,
    decimal? MontoCuotaManual,
    DateOnly FechaEntrega,
    DateOnly? FechaPrimeraCuota,
    decimal PasoRedondeo,
    FormaPagoCapital FormaPagoCapital = FormaPagoCapital.Repartido);

public sealed record CuotaPlan(int Numero, DateOnly Fecha, decimal Monto, decimal Capital, decimal Interes);

/// <summary>Cálculo de interés, cuotas y fechas (RN-02 a RN-05). No toca la base de datos.</summary>
public sealed record Cronograma(
    decimal Capital,
    decimal InteresTotal,
    decimal Total,
    decimal PasoRedondeo,
    decimal MontoCuota,
    IReadOnlyList<CuotaPlan> Cuotas)
{
    public const int CuotasMaximas = 730;
    public const decimal CapitalMaximo = 10_000_000m;

    public static readonly IReadOnlyList<decimal> PasosValidos = [0.01m, 0.10m, 0.50m, 1.00m];

    public decimal MontoUltimaCuota => Cuotas[^1].Monto;

    public DateOnly FechaPrimera => Cuotas[0].Fecha;

    public DateOnly FechaUltima => Cuotas[^1].Fecha;

    public static Cronograma Generar(CondicionesPrestamo c)
    {
        Validar(c);
        if (c.FormaPagoCapital == FormaPagoCapital.AlFinal)
        {
            return CapitalAlFinal(c);
        }

        var total = c.TipoInteres switch
        {
            TipoInteres.Tasa => Dinero.Redondear(c.Capital * (1 + c.TasaInteres!.Value)),
            TipoInteres.SinInteres => c.Capital,
            _ => c.TotalManual!.Value,
        };

        var n = c.NumeroCuotas;
        var cuotaBase = c.MontoCuotaManual ?? new Dinero(total / n).TechoAlPaso(c.PasoRedondeo).Valor;
        var ultima = total - (cuotaBase * (n - 1));
        if (ultima <= 0)
        {
            throw RedondeoInvalido(c, n);
        }

        var montos = Enumerable.Repeat(cuotaBase, n - 1).Append(ultima).ToArray();
        var capitales = RepartirCapital(montos, c.Capital, total);
        return new Cronograma(c.Capital, total - c.Capital, total, c.PasoRedondeo, cuotaBase, Planificar(c, montos, capitales));
    }

    /// <summary>Cada cuota lleva el interés del mes sobre todo el capital; la última, además, el capital (RN-15).</summary>
    private static Cronograma CapitalAlFinal(CondicionesPrestamo c)
    {
        var n = c.NumeroCuotas;
        var interes = new Dinero(c.Capital * c.TasaInteres!.Value).TechoAlPaso(c.PasoRedondeo).Valor;
        var capitales = Enumerable.Repeat(0m, n - 1).Append(c.Capital).ToArray();
        var montos = capitales.Select(capital => capital + interes).ToArray();
        return new Cronograma(c.Capital, interes * n, c.Capital + (interes * n), c.PasoRedondeo, interes, Planificar(c, montos, capitales));
    }

    private static CuotaPlan[] Planificar(CondicionesPrestamo c, decimal[] montos, decimal[] capitales)
    {
        var primera = PrimeraFecha(c);
        return [.. montos.Select((monto, i) =>
            new CuotaPlan(i + 1, FechaDeCuota(c, primera, i), monto, capitales[i], monto - capitales[i]))];
    }

    /// <summary>Fecha efectiva de la primera cuota: la enviada o la de RN-02, ajustada en Mensual (D-F13).</summary>
    public static DateOnly PrimeraFecha(CondicionesPrestamo c) => c.Modalidad switch
    {
        Modalidad.Diario => c.FechaPrimeraCuota ?? c.FechaEntrega.AddDays(1),
        Modalidad.Semanal => c.FechaPrimeraCuota ?? c.FechaEntrega.AddDays(7),
        Modalidad.Mensual => EnMes(c.FechaPrimeraCuota ?? c.FechaEntrega.AddMonths(1), c.ReglaMensual!.Value, c.DiaPagoMensual),
        _ => c.FechaPrimeraCuota
             ?? throw Invalidas("La fecha libre exige indicar la fecha de pago."),
    };

    /// <summary>El día de la regla mensual dentro del mes de <paramref name="referencia"/>.</summary>
    public static DateOnly EnMes(DateOnly referencia, ReglaMensual regla, int? dia)
    {
        var dias = DateTime.DaysInMonth(referencia.Year, referencia.Month);
        return new DateOnly(referencia.Year, referencia.Month, regla == ReglaMensual.FinDeMes ? dias : Math.Min(dia!.Value, dias));
    }

    private static DateOnly FechaDeCuota(CondicionesPrestamo c, DateOnly primera, int i) => c.Modalidad switch
    {
        Modalidad.Diario => primera.AddDays(i),
        Modalidad.Semanal => primera.AddDays(7 * i),
        Modalidad.Mensual => EnMes(primera.AddMonths(i), c.ReglaMensual!.Value, c.DiaPagoMensual),
        _ => primera,
    };

    /// <summary>Reparto proporcional; la última absorbe la diferencia y ninguna parte queda negativa (RN-05, D-F14).</summary>
    private static decimal[] RepartirCapital(decimal[] montos, decimal capital, decimal total)
    {
        var n = montos.Length;
        var capitales = new decimal[n];
        for (var i = 0; i < n - 1; i++)
        {
            capitales[i] = Dinero.Redondear(montos[i] * capital / total);
        }

        capitales[n - 1] = capital - capitales.Sum();

        // Si la última quedó fuera de [0, monto], se mueven céntimos con las anteriores.
        for (var i = n - 2; i >= 0 && capitales[n - 1] < 0; i--)
        {
            var mover = Math.Min(-capitales[n - 1], capitales[i]);
            capitales[i] -= mover;
            capitales[n - 1] += mover;
        }

        for (var i = n - 2; i >= 0 && capitales[n - 1] > montos[n - 1]; i--)
        {
            var mover = Math.Min(capitales[n - 1] - montos[n - 1], montos[i] - capitales[i]);
            capitales[i] += mover;
            capitales[n - 1] -= mover;
        }

        return capitales;
    }

    private static void Validar(CondicionesPrestamo c)
    {
        if (c.Capital <= 0 || c.Capital > CapitalMaximo)
        {
            throw Invalidas("El capital debe ser mayor a 0 y como máximo 10,000,000.");
        }

        if (c.NumeroCuotas < 1 || c.NumeroCuotas > CuotasMaximas || (c.Modalidad == Modalidad.FechaLibre && c.NumeroCuotas != 1))
        {
            throw Invalidas("El número de cuotas no es válido.");
        }

        if (!PasosValidos.Contains(c.PasoRedondeo))
        {
            throw Invalidas("El paso de redondeo no es válido.");
        }

        if (c.TipoInteres == TipoInteres.Tasa && c.TasaInteres is not >= 0)
        {
            throw Invalidas("Indique la tasa de interés.");
        }

        if (c.TipoInteres == TipoInteres.Manual && !(c.TotalManual >= c.Capital))
        {
            throw Invalidas("El total no puede ser menor que el capital.");
        }

        if (c.MontoCuotaManual is not null && (c.TipoInteres != TipoInteres.Manual || c.MontoCuotaManual <= 0))
        {
            throw Invalidas("El monto de cuota manual solo se permite con total manual.");
        }

        if (c.Modalidad == Modalidad.Mensual
            && (c.ReglaMensual is null || (c.ReglaMensual == Prestamos.ReglaMensual.DiaFijo && c.DiaPagoMensual is not (>= 1 and <= 31))))
        {
            throw Invalidas("Indique el día de pago mensual.");
        }

        if (c.FormaPagoCapital == FormaPagoCapital.AlFinal)
        {
            ValidarCapitalAlFinal(c);
        }

        if (c.Modalidad == Modalidad.FechaLibre && !(c.FechaPrimeraCuota > c.FechaEntrega))
        {
            throw Invalidas("La fecha de pago debe ser posterior a la entrega.");
        }

        if (c.FechaPrimeraCuota is not null && PrimeraFecha(c) < c.FechaEntrega)
        {
            throw Invalidas("La primera cuota no puede ser anterior a la entrega.");
        }
    }

    private static void ValidarCapitalAlFinal(CondicionesPrestamo c)
    {
        if (c.Modalidad != Modalidad.Mensual)
        {
            throw Invalidas("El capital al final solo se permite en la modalidad mensual.");
        }

        if (c.TipoInteres != TipoInteres.Tasa || c.TasaInteres is not > 0)
        {
            throw Invalidas("El capital al final exige una tasa de interés mensual mayor que 0.");
        }

        if (c.NumeroCuotas < 2)
        {
            throw Invalidas("El capital al final exige al menos 2 cuotas.");
        }
    }

    private static DomainException Invalidas(string mensaje) => new("condiciones_invalidas", mensaje);

    private static DomainException RedondeoInvalido(CondicionesPrestamo c, int n)
    {
        var sugerencia = c.MontoCuotaManual is not null
            ? "Reduzca el monto de cuota o el número de cuotas."
            : c.PasoRedondeo > Dinero.Centimo
                ? "Use un paso de redondeo menor (por ejemplo S/ 0.01) o menos cuotas."
                : "Reduzca el número de cuotas.";
        return new DomainException(
            "redondeo_invalido",
            $"Con {n} cuotas la última quedaría en cero o negativa. {sugerencia}",
            new Dictionary<string, object?> { ["sugerencia"] = sugerencia });
    }
}
