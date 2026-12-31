using FluentValidation;
using Prestamos.Application.Mediator;

namespace Prestamos.Application.Auth;

/// <param name="Texto">Versión sin formato, para lectores que no muestran HTML.</param>
public sealed record CorreoSaliente(string Para, string Asunto, string Texto, string Html);

public interface IEnviadorCorreo
{
    /// <summary>false si el ambiente no tiene correo configurado.</summary>
    bool Configurado { get; }

    Task EnviarAsync(CorreoSaliente correo, CancellationToken ct);
}

/// <summary>Envío fuera de la petición: la respuesta tarda lo mismo exista o no la cuenta.</summary>
public interface IColaCorreo
{
    void Encolar(CorreoSaliente correo);
}

public interface IServicioRecuperacion
{
    bool Disponible { get; }

    Task SolicitarAsync(string email, CancellationToken ct);

    Task RestablecerAsync(string token, string password, CancellationToken ct);
}

public sealed record SolicitarRecuperacionCommand(string Email) : IRequest<Unit>;

public sealed record RestablecerPasswordCommand(string Token, string Password) : IRequest<Unit>;

internal sealed class SolicitarRecuperacionValidator : AbstractValidator<SolicitarRecuperacionCommand>
{
    public SolicitarRecuperacionValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Ingrese el correo.")
            .EmailAddress().WithMessage("Correo no válido.")
            .MaximumLength(256).WithMessage("Correo demasiado largo.");
    }
}

internal sealed class RestablecerPasswordValidator : AbstractValidator<RestablecerPasswordCommand>
{
    public RestablecerPasswordValidator()
    {
        RuleFor(x => x.Token).NotEmpty().WithMessage("Falta el enlace.").MaximumLength(200);
        RuleFor(x => x.Password).NotEmpty().WithMessage("Ingrese la contraseña.")
            .Length(10, 128).WithMessage("Debe tener entre 10 y 128 caracteres.")
            .Must(p => p is not null && p.Any(char.IsUpper) && p.Any(char.IsLower) && p.Any(char.IsDigit))
            .WithMessage("Debe incluir mayúscula, minúscula y número.");
    }
}

internal sealed class SolicitarRecuperacionHandler(IServicioRecuperacion servicio)
    : IRequestHandler<SolicitarRecuperacionCommand, Unit>
{
    public async Task<Unit> Handle(SolicitarRecuperacionCommand request, CancellationToken ct)
    {
        await servicio.SolicitarAsync(request.Email, ct);
        return default;
    }
}

internal sealed class RestablecerPasswordHandler(IServicioRecuperacion servicio)
    : IRequestHandler<RestablecerPasswordCommand, Unit>
{
    public async Task<Unit> Handle(RestablecerPasswordCommand request, CancellationToken ct)
    {
        await servicio.RestablecerAsync(request.Token, request.Password, ct);
        return default;
    }
}
