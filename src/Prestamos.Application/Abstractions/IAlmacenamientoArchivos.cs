namespace Prestamos.Application.Abstractions;

/// <summary>Archivos privados. Las rutas devueltas llevan el tenant como prefijo y el nombre es aleatorio.</summary>
public interface IAlmacenamientoArchivos
{
    /// <param name="contenido">Contenido ya validado (tipo real y tamaño).</param>
    /// <param name="extension">Sin punto (p. ej. "pdf").</param>
    /// <param name="contentType">MIME con el que se servirá.</param>
    /// <param name="ct">Cancelación.</param>
    Task<string> GuardarAsync(Stream contenido, string extension, string contentType, CancellationToken ct);

    /// <returns>null si no existe o no pertenece al tenant actual.</returns>
    Task<Stream?> AbrirAsync(string ruta, CancellationToken ct);

    /// <summary>Borra todos los archivos del tenant en curso.</summary>
    Task EliminarDelTenantAsync(CancellationToken ct);
}
