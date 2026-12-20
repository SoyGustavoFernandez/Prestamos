using System.Globalization;

namespace Prestamos.Domain.Common;

/// <summary>Importe en soles sobre <see cref="decimal"/> con redondeo explícito. Nunca float/double.</summary>
public readonly record struct Dinero(decimal Valor)
{
    public const decimal Centimo = 0.01m;

    /// <summary>A céntimos, mitades alejándose de cero (D-F14).</summary>
    public Dinero Redondeado() => new(Redondear(Valor));

    /// <summary>ceil(x / paso) × paso (RN-04).</summary>
    public Dinero TechoAlPaso(decimal paso) => new(decimal.Ceiling(Valor / paso) * paso);

    public static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>"1,234.56", sin símbolo.</summary>
    public static string Formatear(decimal valor) => valor.ToString("#,##0.00", CultureInfo.InvariantCulture);

    public override string ToString() => Formatear(Valor);
}
