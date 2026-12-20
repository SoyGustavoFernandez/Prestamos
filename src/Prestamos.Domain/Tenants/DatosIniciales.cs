using Prestamos.Domain.Common;

namespace Prestamos.Domain.Tenants;

public static class DatosIniciales
{
    /// <summary>Configuración, 3 plantillas de mensaje y 1 de contrato por defecto (D-F12).</summary>
    public static IReadOnlyList<EntidadDeTenant> Crear() =>
    [
        new ConfiguracionTenant(),
        .. Enum.GetValues<TipoMensaje>().Select(t => new PlantillaMensaje(t)),
        new PlantillaContrato(1, PlantillaContrato.Predeterminada),
    ];
}
