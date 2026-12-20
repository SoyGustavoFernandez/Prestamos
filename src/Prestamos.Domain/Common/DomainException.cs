namespace Prestamos.Domain.Common;

/// <summary>
/// Violación de una regla de negocio. La API la traduce a 422 con <see cref="Codigo"/> como `code`
/// (ver docs/contrato-api.md §1.1). El mensaje se muestra al usuario: sin datos personales.
/// </summary>
public class DomainException(string codigo, string mensaje, IReadOnlyDictionary<string, object?>? datos = null)
    : Exception(mensaje)
{
    public string Codigo { get; } = codigo;

    public IReadOnlyDictionary<string, object?> Datos { get; } = datos ?? new Dictionary<string, object?>();
}
