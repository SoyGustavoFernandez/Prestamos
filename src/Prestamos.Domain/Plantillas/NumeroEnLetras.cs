namespace Prestamos.Domain.Plantillas;

/// <summary>"MIL CON 00/100 SOLES" (D-F19).</summary>
public static class NumeroEnLetras
{
    private static readonly string[] Unidades =
    [
        "", "UN", "DOS", "TRES", "CUATRO", "CINCO", "SEIS", "SIETE", "OCHO", "NUEVE", "DIEZ", "ONCE", "DOCE", "TRECE",
        "CATORCE", "QUINCE", "DIECISÉIS", "DIECISIETE", "DIECIOCHO", "DIECINUEVE", "VEINTE", "VEINTIÚN", "VEINTIDÓS",
        "VEINTITRÉS", "VEINTICUATRO", "VEINTICINCO", "VEINTISÉIS", "VEINTISIETE", "VEINTIOCHO", "VEINTINUEVE",
    ];

    private static readonly string[] Decenas =
        ["", "", "", "TREINTA", "CUARENTA", "CINCUENTA", "SESENTA", "SETENTA", "OCHENTA", "NOVENTA"];

    private static readonly string[] Centenas =
    [
        "", "CIENTO", "DOSCIENTOS", "TRESCIENTOS", "CUATROCIENTOS", "QUINIENTOS", "SEISCIENTOS", "SETECIENTOS",
        "OCHOCIENTOS", "NOVECIENTOS",
    ];

    public static string Soles(decimal monto)
    {
        var entero = (long)decimal.Truncate(monto);
        var centimos = (int)((monto - entero) * 100);
        var letras = entero == 0 ? "CERO" : Convertir(entero);

        // "UN MILLÓN DE SOLES" cuando la cifra termina en millones exactos.
        var de = entero >= 1_000_000 && entero % 1_000_000 == 0 ? "DE " : string.Empty;
        return $"{letras} CON {centimos:00}/100 {de}SOLES";
    }

    private static string Convertir(long n)
    {
        if (n >= 1_000_000)
        {
            var millones = n / 1_000_000;
            var inicio = millones == 1 ? "UN MILLÓN" : $"{Convertir(millones)} MILLONES";
            return Unir(inicio, n % 1_000_000);
        }

        if (n >= 1000)
        {
            var miles = n / 1000;
            var inicio = miles == 1 ? "MIL" : $"{Convertir(miles)} MIL";
            return Unir(inicio, n % 1000);
        }

        if (n == 100)
        {
            return "CIEN";
        }

        if (n >= 100)
        {
            return Unir(Centenas[n / 100], n % 100);
        }

        if (n < 30)
        {
            return Unidades[n];
        }

        return n % 10 == 0 ? Decenas[n / 10] : $"{Decenas[n / 10]} Y {Unidades[n % 10]}";
    }

    private static string Unir(string inicio, long resto) => resto == 0 ? inicio : $"{inicio} {Convertir(resto)}";
}
