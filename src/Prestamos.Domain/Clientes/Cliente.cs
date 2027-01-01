using Prestamos.Domain.Common;

namespace Prestamos.Domain.Clientes;

/// <summary>DNI peruano: 8 dígitos.</summary>
public static class Dni
{
    public static bool EsValido(string? dni) => dni is { Length: 8 } && dni.All(char.IsAsciiDigit);
}

/// <summary>Celular peruano normalizado a 51XXXXXXXXX (RN-12, D-F17).</summary>
public static class Telefono
{
    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var limpio = texto.Trim().Replace(" ", string.Empty).Replace("-", string.Empty);
        if (limpio.StartsWith('+'))
        {
            limpio = limpio[1..];
        }

        if (!limpio.All(char.IsAsciiDigit))
        {
            return null;
        }

        if (limpio.Length == 11 && limpio.StartsWith("51", StringComparison.Ordinal))
        {
            limpio = limpio[2..];
        }

        return limpio.Length == 9 && limpio[0] == '9' ? "51" + limpio : null;
    }
}

public sealed record DatosCliente(
    string Nombres,
    string Apellidos,
    string? Dni,
    string Telefono,
    string? Direccion,
    string? Referencia,
    string? Notas);

public sealed class Cliente : EntidadDeTenant
{
    private Cliente()
    {
    }

    public Cliente(DatosCliente datos)
    {
        Actualizar(datos);
    }

    /// <summary>Cobrador que puede ver a este cliente, además del propietario.</summary>
    public Guid? CobradorId { get; private set; }

    public void AsignarCobrador(Guid? cobradorId) => CobradorId = cobradorId;

    public string Nombres { get; private set; } = string.Empty;

    public string Apellidos { get; private set; } = string.Empty;

    public string? Dni { get; private set; }

    public string Telefono { get; private set; } = string.Empty;

    public string? Direccion { get; private set; }

    public string? Referencia { get; private set; }

    public string? Notas { get; private set; }

    public bool Activo { get; private set; } = true;

    public string NombreCompleto => $"{Nombres} {Apellidos}";

    public void Actualizar(DatosCliente datos)
    {
        var nombres = datos.Nombres?.Trim();
        var apellidos = datos.Apellidos?.Trim();
        if (string.IsNullOrEmpty(nombres) || nombres.Length > 100 || string.IsNullOrEmpty(apellidos) || apellidos.Length > 100)
        {
            throw Invalido("Los nombres y apellidos son obligatorios (máximo 100 caracteres).");
        }

        var dni = Vacio(datos.Dni);
        if (dni is not null && !Clientes.Dni.EsValido(dni))
        {
            throw Invalido("El DNI debe tener 8 dígitos.");
        }

        Nombres = nombres;
        Apellidos = apellidos;
        Dni = dni;
        Telefono = Clientes.Telefono.Normalizar(datos.Telefono) ?? throw Invalido("Teléfono no válido.");
        Direccion = Vacio(datos.Direccion);
        Referencia = Vacio(datos.Referencia);
        Notas = Vacio(datos.Notas);
    }

    public void Desactivar() => Activo = false;

    public void Activar() => Activo = true;

    public void ExigirActivo()
    {
        if (!Activo)
        {
            throw new DomainException("cliente_inactivo", "El cliente está desactivado.");
        }
    }

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static DomainException Invalido(string mensaje) => new("cliente_invalido", mensaje);
}
