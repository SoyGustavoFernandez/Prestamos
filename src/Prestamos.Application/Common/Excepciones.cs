namespace Prestamos.Application.Common;

public enum TipoError
{
    NoAutenticado,
    Prohibido,
    NoEncontrado,
    Conflicto,
    DemasiadoGrande,
    TipoNoPermitido,
}

/// <summary>Error de aplicación que la API traduce a ProblemDetails. Para reglas de negocio usar DomainException.</summary>
public class ApplicationError(TipoError tipo, string codigo, string mensaje) : Exception(mensaje)
{
    public TipoError Tipo { get; } = tipo;

    public string Codigo { get; } = codigo;

    public static ApplicationError NoEncontrado() =>
        new(TipoError.NoEncontrado, "no_encontrado", "No se encontró el recurso solicitado.");

    public static ApplicationError Conflicto(string codigo, string mensaje) =>
        new(TipoError.Conflicto, codigo, mensaje);
}
