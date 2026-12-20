using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Prestamos.Application.Mediator;

internal sealed class Sender(IServiceProvider services) : ISender
{
    private static readonly ConcurrentDictionary<Type, object> Invocadores = new();

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var invocador = (Invocador<TResponse>)Invocadores.GetOrAdd(
            request.GetType(),
            static tipo => Activator.CreateInstance(typeof(Invocador<,>).MakeGenericType(tipo, typeof(TResponse)))!);
        return invocador.Invocar(request, services, ct);
    }

    private abstract class Invocador<TResponse>
    {
        public abstract Task<TResponse> Invocar(IRequest<TResponse> request, IServiceProvider sp, CancellationToken ct);
    }

    private sealed class Invocador<TRequest, TResponse> : Invocador<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> Invocar(IRequest<TResponse> request, IServiceProvider sp, CancellationToken ct)
        {
            var tipado = (TRequest)request;
            // El handler se resuelve al final de la cadena: la validación ocurre antes.
            RequestHandlerDelegate<TResponse> siguiente =
                () => sp.GetRequiredService<IRequestHandler<TRequest, TResponse>>().Handle(tipado, ct);

            foreach (var behavior in sp.GetServices<IPipelineBehavior<TRequest, TResponse>>().Reverse())
            {
                var next = siguiente;
                siguiente = () => behavior.Handle(tipado, next, ct);
            }

            return siguiente();
        }
    }
}
