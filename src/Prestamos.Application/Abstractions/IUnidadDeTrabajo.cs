namespace Prestamos.Application.Abstractions;

public interface IUnidadDeTrabajo
{
    /// <exception cref="ConcurrenciaException">rowversion desactualizado o interbloqueo.</exception>
    /// <exception cref="ViolacionUnicaException">índice único violado.</exception>
    Task<int> GuardarCambiosAsync(CancellationToken ct);

    /// <summary>Olvida los cambios pendientes (tras un guardado fallido).</summary>
    void Descartar();
}
