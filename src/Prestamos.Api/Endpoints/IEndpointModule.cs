namespace Prestamos.Api.Endpoints;

/// <summary>
/// Cada área de la API implementa este contrato; se descubren solas. El grupo recibido es `/api/v1`
/// y todo exige JWT salvo que el endpoint use AllowAnonymous.
/// </summary>
public interface IEndpointModule
{
    void Map(IEndpointRouteBuilder api);
}

internal static class EndpointModules
{
    public static void MapEndpointModules(this WebApplication app, IEndpointRouteBuilder api)
    {
        foreach (var tipo in typeof(EndpointModules).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IEndpointModule))))
        {
            ((IEndpointModule)ActivatorUtilities.CreateInstance(app.Services, tipo)).Map(api);
        }
    }
}
