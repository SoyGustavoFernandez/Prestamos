using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Mediator;

namespace Prestamos.Application;

public static class DependencyInjection
{
    /// <summary>Registra el mediador y, por escaneo, todos los handlers y validadores de esta capa.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;
        services.AddScoped<ISender, Sender>();
        services.AddScoped<Common.ContextoNegocio>();
        services.AddScoped<Pagos.OperacionesPrestamo>();
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        foreach (var tipo in assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false }))
        {
            foreach (var contrato in tipo.GetInterfaces().Where(i =>
                         i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>)))
            {
                services.AddScoped(contrato, tipo);
            }
        }

        return services;
    }
}
