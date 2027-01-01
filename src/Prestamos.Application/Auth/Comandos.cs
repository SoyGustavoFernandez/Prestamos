using FluentValidation;
using Prestamos.Application.Mediator;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Auth;

public sealed record RegistrarCommand(string NombreNegocio, string Nombre, string Email, string Password, bool AceptaTerminos = false)
    : IRequest<Sesion?>;

public sealed record VerificarCorreoCommand(string Token) : IRequest<Unit>;

public sealed record LoginCommand(string Email, string Password) : IRequest<Sesion>;

/// <summary>`Credential` es el ID token que entrega el botón de Google. `NombreNegocio` solo se pide la primera vez.</summary>
public sealed record IniciarConGoogleCommand(string Credential, string? NombreNegocio, bool AceptaTerminos = false) : IRequest<Sesion>;

public sealed record RefrescarCommand(string? RefreshToken) : IRequest<Sesion>;

public sealed record CerrarSesionCommand(string? RefreshToken) : IRequest<Unit>;

public sealed record ObtenerUsuarioQuery(Guid UsuarioId) : IRequest<UsuarioDto>;

internal sealed class RegistrarValidator : AbstractValidator<RegistrarCommand>
{
    public RegistrarValidator()
    {
        RuleFor(x => x.NombreNegocio).NotEmpty().WithMessage("Ingrese el nombre del negocio.")
            .Length(2, Tenant.NombreMaximo).WithMessage("Debe tener entre 2 y 150 caracteres.");
        RuleFor(x => x.AceptaTerminos).Equal(true).WithMessage("Debe aceptar los términos y la política de privacidad.");
        RuleFor(x => x.Nombre).NotEmpty().WithMessage("Ingrese su nombre.")
            .Length(2, 100).WithMessage("Debe tener entre 2 y 100 caracteres.");
        RuleFor(x => x.Email).NotEmpty().WithMessage("Ingrese el correo.")
            .EmailAddress().WithMessage("Correo no válido.")
            .MaximumLength(256).WithMessage("Correo demasiado largo.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("Ingrese la contraseña.")
            .Length(10, 128).WithMessage("Debe tener entre 10 y 128 caracteres.")
            .Must(p => p is not null && p.Any(char.IsUpper) && p.Any(char.IsLower) && p.Any(char.IsDigit))
            .WithMessage("Debe incluir mayúscula, minúscula y número.");
    }
}

internal sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Ingrese el correo.").MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().WithMessage("Ingrese la contraseña.").MaximumLength(128);
    }
}

internal sealed class IniciarConGoogleValidator : AbstractValidator<IniciarConGoogleCommand>
{
    public IniciarConGoogleValidator()
    {
        RuleFor(x => x.Credential).NotEmpty().WithMessage("Falta la respuesta de Google.").MaximumLength(4096);
        RuleFor(x => x.NombreNegocio)
            .Must(n => n is null || n.Trim().Length is >= 2 and <= Tenant.NombreMaximo)
            .WithMessage("Debe tener entre 2 y 150 caracteres.");
        RuleFor(x => x.AceptaTerminos).Equal(true).When(x => x.NombreNegocio is not null)
            .WithMessage("Debe aceptar los términos y la política de privacidad.");
    }
}

internal sealed class IniciarConGoogleHandler(IServicioAutenticacion auth) : IRequestHandler<IniciarConGoogleCommand, Sesion>
{
    public Task<Sesion> Handle(IniciarConGoogleCommand request, CancellationToken ct) =>
        auth.IniciarConGoogleAsync(request, ct);
}

internal sealed class VerificarCorreoHandler(IServicioAutenticacion auth) : IRequestHandler<VerificarCorreoCommand, Unit>
{
    public async Task<Unit> Handle(VerificarCorreoCommand request, CancellationToken ct)
    {
        await auth.VerificarCorreoAsync(request.Token ?? string.Empty, ct);
        return default;
    }
}

internal sealed class RegistrarHandler(IServicioAutenticacion auth) : IRequestHandler<RegistrarCommand, Sesion?>
{
    public Task<Sesion?> Handle(RegistrarCommand request, CancellationToken ct) => auth.RegistrarAsync(request, ct);
}

internal sealed class LoginHandler(IServicioAutenticacion auth) : IRequestHandler<LoginCommand, Sesion>
{
    public Task<Sesion> Handle(LoginCommand request, CancellationToken ct) =>
        auth.IniciarSesionAsync(request.Email, request.Password, ct);
}

internal sealed class RefrescarHandler(IServicioAutenticacion auth) : IRequestHandler<RefrescarCommand, Sesion>
{
    public Task<Sesion> Handle(RefrescarCommand request, CancellationToken ct) =>
        auth.RefrescarAsync(request.RefreshToken, ct);
}

internal sealed class CerrarSesionHandler(IServicioAutenticacion auth) : IRequestHandler<CerrarSesionCommand, Unit>
{
    public async Task<Unit> Handle(CerrarSesionCommand request, CancellationToken ct)
    {
        await auth.CerrarSesionAsync(request.RefreshToken, ct);
        return default;
    }
}

internal sealed class ObtenerUsuarioHandler(IServicioAutenticacion auth) : IRequestHandler<ObtenerUsuarioQuery, UsuarioDto>
{
    public Task<UsuarioDto> Handle(ObtenerUsuarioQuery request, CancellationToken ct) =>
        auth.ObtenerUsuarioAsync(request.UsuarioId, ct);
}
