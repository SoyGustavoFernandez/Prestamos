using Prestamos.Domain.Common;

namespace Prestamos.Domain.Auditoria;

/// <summary>RN-14. Usuario y fecha UTC quedan en CreadoPor / CreadoEn.</summary>
public sealed class RegistroAuditoria : EntidadDeTenant
{
    private RegistroAuditoria()
    {
    }

    public RegistroAuditoria(string accion, string entidad, Guid entidadId, string? datosJson)
    {
        Accion = accion;
        Entidad = entidad;
        EntidadId = entidadId;
        DatosJson = datosJson;
    }

    public string Accion { get; private set; } = string.Empty;

    public string Entidad { get; private set; } = string.Empty;

    public Guid EntidadId { get; private set; }

    public string? DatosJson { get; private set; }
}
