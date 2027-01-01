using FluentValidation;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Application.Prestamos;
using Prestamos.Domain.Clientes;

namespace Prestamos.Application.Clientes;

public sealed record BuscarClientesQuery(string? Texto, bool? Activo, int? Page, int? PageSize)
    : IRequest<Paginado<ClienteResumenDto>>;

public sealed record CrearClienteCommand(ClienteInput Datos) : IRequest<ClienteDto>;

public sealed record ObtenerClienteQuery(Guid Id) : IRequest<ClienteDetalleDto>;

public sealed record ActualizarClienteCommand(Guid Id, ClienteInput Datos) : IRequest<ClienteDto>;

public sealed record CambiarEstadoClienteCommand(Guid Id, bool Activo) : IRequest<ClienteDto>;

internal sealed class BuscarClientesValidator : AbstractValidator<BuscarClientesQuery>
{
    public BuscarClientesValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, Util.PaginaNumeroMaximo).When(x => x.Page is not null)
            .WithMessage("Debe estar entre 1 y 1,000,000.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, Util.PaginaMaxima).When(x => x.PageSize is not null)
            .WithMessage("Debe estar entre 1 y 100.");
        RuleFor(x => x.Texto).MaximumLength(100).WithMessage("Máximo 100 caracteres.");
    }
}

internal sealed class ClienteInputValidator : AbstractValidator<ClienteInput>
{
    public ClienteInputValidator()
    {
        RuleFor(x => x.Nombres).NotEmpty().WithMessage("Ingrese los nombres.").MaximumLength(100).WithMessage("Máximo 100 caracteres.");
        RuleFor(x => x.Apellidos).NotEmpty().WithMessage("Ingrese los apellidos.").MaximumLength(100).WithMessage("Máximo 100 caracteres.");
        RuleFor(x => x.Dni).Must(d => string.IsNullOrWhiteSpace(d) || Dni.EsValido(d.Trim()))
            .WithMessage("El DNI debe tener 8 dígitos.");
        RuleFor(x => x.Telefono).NotEmpty().WithMessage("Ingrese el teléfono.")
            .Must(t => Telefono.Normalizar(t) is not null).WithMessage("Ingrese un celular peruano de 9 dígitos que empiece en 9.");
        RuleFor(x => x.Direccion).MaximumLength(250).WithMessage("Máximo 250 caracteres.");
        RuleFor(x => x.Referencia).MaximumLength(250).WithMessage("Máximo 250 caracteres.");
        RuleFor(x => x.Notas).MaximumLength(1000).WithMessage("Máximo 1000 caracteres.");
    }
}

internal sealed class CrearClienteValidator : AbstractValidator<CrearClienteCommand>
{
    public CrearClienteValidator() => RuleFor(x => x.Datos).NotNull().SetValidator(new ClienteInputValidator());
}

internal sealed class ActualizarClienteValidator : AbstractValidator<ActualizarClienteCommand>
{
    public ActualizarClienteValidator() => RuleFor(x => x.Datos).NotNull().SetValidator(new ClienteInputValidator());
}

internal static class ClienteDatos
{
    public static DatosCliente ADatos(this ClienteInput i) =>
        new(i.Nombres, i.Apellidos, i.Dni, i.Telefono, i.Direccion, i.Referencia, i.Notas);
}

internal sealed class BuscarClientesHandler(ContextoNegocio contexto, IConsultas consultas)
    : IRequestHandler<BuscarClientesQuery, Paginado<ClienteResumenDto>>
{
    public async Task<Paginado<ClienteResumenDto>> Handle(BuscarClientesQuery r, CancellationToken ct) =>
        await consultas.BuscarClientesAsync(r.Texto, r.Activo, r.Page ?? 1, r.PageSize ?? 20, await contexto.HoyAsync(ct), ct);
}

internal sealed class CrearClienteHandler(
    IClientesRepositorio clientes,
    IControlPlan plan,
    IAuditoria auditoria,
    IUnidadDeTrabajo uow) : IRequestHandler<CrearClienteCommand, ClienteDto>
{
    public async Task<ClienteDto> Handle(CrearClienteCommand request, CancellationToken ct)
    {
        await plan.ExigirAsync(RecursoPlan.Cliente, ct);
        var cliente = new Cliente(request.Datos.ADatos());
        await ExigirDniLibre(clientes, cliente.Dni, null, ct);
        clientes.Agregar(cliente);
        auditoria.Registrar("ClienteCreado", "Cliente", cliente.Id);
        try
        {
            await uow.GuardarCambiosAsync(ct);
        }
        catch (ViolacionUnicaException)
        {
            throw DniDuplicado();
        }

        return cliente.ADto();
    }

    internal static async Task ExigirDniLibre(IClientesRepositorio clientes, string? dni, Guid? excluir, CancellationToken ct)
    {
        if (dni is not null && await clientes.ExisteDniAsync(dni, excluir, ct))
        {
            throw DniDuplicado();
        }
    }

    internal static ApplicationError DniDuplicado() =>
        ApplicationError.Conflicto("dni_duplicado", "Ya existe un cliente con ese DNI.");
}

internal sealed class ObtenerClienteHandler(ContextoNegocio contexto, IClientesRepositorio clientes, IConsultas consultas)
    : IRequestHandler<ObtenerClienteQuery, ClienteDetalleDto>
{
    public async Task<ClienteDetalleDto> Handle(ObtenerClienteQuery request, CancellationToken ct)
    {
        var c = await clientes.ObtenerAsync(request.Id, ct) ?? throw ApplicationError.NoEncontrado();
        var prestamos = await consultas.PrestamosDeClienteAsync(c.Id, await contexto.HoyAsync(ct), ct);
        var vigentes = prestamos.Where(p => p.Estado is Domain.Prestamos.EstadoPrestamo.Activo or Domain.Prestamos.EstadoPrestamo.Prorrogado).ToList();
        var totales = new TotalesClienteDto(
            vigentes.Count,
            prestamos.Count,
            vigentes.Sum(p => p.SaldoPendiente),
            await consultas.CapitalPendienteDeClienteAsync(c.Id, ct),
            vigentes.Sum(p => p.MontoVencido));
        return new ClienteDetalleDto(
            c.Nombres, c.Apellidos, c.Dni, c.Telefono, c.Direccion, c.Referencia, c.Notas,
            c.Id, c.NombreCompleto, c.Activo, c.CreadoEn, totales, prestamos);
    }
}

internal sealed class ActualizarClienteHandler(IClientesRepositorio clientes, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<ActualizarClienteCommand, ClienteDto>
{
    public async Task<ClienteDto> Handle(ActualizarClienteCommand request, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerAsync(request.Id, ct) ?? throw ApplicationError.NoEncontrado();
        cliente.Actualizar(request.Datos.ADatos());
        await CrearClienteHandler.ExigirDniLibre(clientes, cliente.Dni, cliente.Id, ct);
        auditoria.Registrar("ClienteActualizado", "Cliente", cliente.Id);
        try
        {
            await uow.GuardarCambiosAsync(ct);
        }
        catch (ViolacionUnicaException)
        {
            throw CrearClienteHandler.DniDuplicado();
        }

        return cliente.ADto();
    }
}

internal sealed class CambiarEstadoClienteHandler(
    IClientesRepositorio clientes, IControlPlan plan, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<CambiarEstadoClienteCommand, ClienteDto>
{
    public async Task<ClienteDto> Handle(CambiarEstadoClienteCommand request, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerAsync(request.Id, ct) ?? throw ApplicationError.NoEncontrado();
        if (request.Activo)
        {
            if (!cliente.Activo)
            {
                await plan.ExigirAsync(RecursoPlan.Cliente, ct);
            }

            cliente.Activar();
        }
        else
        {
            cliente.Desactivar();
        }

        auditoria.Registrar(request.Activo ? "ClienteActivado" : "ClienteDesactivado", "Cliente", cliente.Id);
        await uow.GuardarCambiosAsync(ct);
        return cliente.ADto();
    }
}
