using FluentValidation;

namespace Prestamos.Application.Mediator;

internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var errores = new List<FluentValidation.Results.ValidationFailure>();
        foreach (var validator in validators)
        {
            errores.AddRange((await validator.ValidateAsync(request, ct)).Errors);
        }

        return errores.Count == 0 ? await next() : throw new ValidationException(errores);
    }
}
