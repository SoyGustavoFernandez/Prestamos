namespace Prestamos.Domain.Common;

/// <summary>Base de toda entidad persistida. La infraestructura rellena los campos de auditoría.</summary>
public abstract class Entidad
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    public DateTimeOffset CreadoEn { get; private set; }

    public Guid? CreadoPor { get; private set; }

    public DateTimeOffset? ModificadoEn { get; private set; }

    public Guid? ModificadoPor { get; private set; }

    public void MarcarCreacion(DateTimeOffset cuando, Guid? usuarioId)
    {
        CreadoEn = cuando;
        CreadoPor = usuarioId;
    }

    public void MarcarModificacion(DateTimeOffset cuando, Guid? usuarioId)
    {
        ModificadoEn = cuando;
        ModificadoPor = usuarioId;
    }
}

/// <summary>
/// Toda entidad que implemente esta interfaz queda aislada por tenant (RN-01): filtro global de
/// lectura y asignación/rechazo de <see cref="TenantId"/> al guardar.
/// </summary>
public interface IPerteneceATenant
{
    Guid TenantId { get; }
}

public abstract class EntidadDeTenant : Entidad, IPerteneceATenant
{
    public Guid TenantId { get; private set; }
}
