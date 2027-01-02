using FluentValidation;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Plantillas;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Configuracion;

public sealed record ObtenerConfiguracionQuery : IRequest<ConfiguracionDto>;

public sealed record ActualizarConfiguracionCommand(ConfiguracionDto Datos) : IRequest<ConfiguracionDto>;

public sealed record ListarPlantillasMensajeQuery : IRequest<IReadOnlyList<PlantillaMensajeDto>>;

public sealed record CambiarPlantillaMensajeCommand(TipoMensaje Tipo, string Contenido) : IRequest<PlantillaMensajeDto>;

public sealed record RestaurarPlantillaMensajeCommand(TipoMensaje Tipo) : IRequest<PlantillaMensajeDto>;

internal sealed class ActualizarConfiguracionValidator : AbstractValidator<ActualizarConfiguracionCommand>
{
    public ActualizarConfiguracionValidator()
    {
        RuleFor(x => x.Datos.NombreNegocio).NotEmpty().WithMessage("Ingrese el nombre del negocio.")
            .Length(2, 150).WithMessage("Debe tener entre 2 y 150 caracteres.");
        RuleFor(x => x.Datos.TasasDisponibles).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Indique entre 1 y 10 tasas distintas.").Must(t => t.Count is >= 1 and <= 10 && t.Distinct().Count() == t.Count)
            .WithMessage("Indique entre 1 y 10 tasas distintas.");
        RuleForEach(x => x.Datos.TasasDisponibles).Must(t => t is > 0 and <= 10).WithMessage("Cada tasa debe ser mayor a 0 y como máximo 10.");
        RuleFor(x => x.Datos.PasoRedondeo).Must(p => Cronograma.PasosValidos.Contains(p))
            .WithMessage("El paso debe ser 0.01, 0.10, 0.50 o 1.00.");
        RuleFor(x => x.Datos.ZonaHoraria).Must(z => !string.IsNullOrEmpty(z) && TimeZoneInfo.TryFindSystemTimeZoneById(z, out _))
            .WithMessage("Zona horaria no válida.");
        RuleFor(x => x.Datos.PeriodoProrrogaFechaLibreMeses).InclusiveBetween(1, 12).WithMessage("Debe estar entre 1 y 12.");
        RuleFor(x => x.Datos.DiasAvisoPrevio).InclusiveBetween(0, 30).WithMessage("Debe estar entre 0 y 30.");
        RuleFor(x => x.Datos.PrestamistaNombre).MaximumLength(150).WithMessage("Máximo 150 caracteres.");
        RuleFor(x => x.Datos.PrestamistaDireccion).MaximumLength(250).WithMessage("Máximo 250 caracteres.");
        RuleFor(x => x.Datos.PrestamistaDni).Must(dni => string.IsNullOrWhiteSpace(dni) || Dni.EsValido(dni.Trim()))
            .WithMessage("El DNI debe tener 8 dígitos.");
    }
}

internal sealed class CambiarPlantillaMensajeValidator : AbstractValidator<CambiarPlantillaMensajeCommand>
{
    public CambiarPlantillaMensajeValidator() =>
        RuleFor(x => x.Contenido).NotEmpty().WithMessage("Escriba el mensaje.")
            .MaximumLength(PlantillaMensaje.ContenidoMaximo).WithMessage("Máximo 1000 caracteres.")
            .Must(c => !Marcadores.Desconocidos(c ?? string.Empty, Marcadores.Mensaje).Any())
            .WithMessage("El mensaje tiene un dato entre llaves que no existe. Bórrelo y use «Insertar dato».");
}

internal static class ConfiguracionMapeo
{
    public static ConfiguracionDto ADto(this ConfiguracionTenant c, string nombreNegocio) => new()
    {
        NombreNegocio = nombreNegocio,
        TasasDisponibles = [.. c.TasasDisponibles.Order()],
        PasoRedondeo = c.PasoRedondeo,
        ZonaHoraria = c.ZonaHoraria,
        PeriodoProrrogaFechaLibreMeses = c.PeriodoProrrogaFechaLibreMeses,
        DiasAvisoPrevio = c.DiasAvisoPrevio,
        PrestamistaNombre = c.PrestamistaNombre,
        PrestamistaDni = c.PrestamistaDni,
        PrestamistaDireccion = c.PrestamistaDireccion,
    };

    public static PlantillaMensajeDto ADto(this PlantillaMensaje p) => new(p.Tipo, p.Contenido, p.EsPredeterminada);
}

internal sealed class ObtenerConfiguracionHandler(ContextoNegocio contexto, IConfiguracionRepositorio repo)
    : IRequestHandler<ObtenerConfiguracionQuery, ConfiguracionDto>
{
    public async Task<ConfiguracionDto> Handle(ObtenerConfiguracionQuery request, CancellationToken ct) =>
        (await contexto.ConfiguracionAsync(ct)).ADto((await repo.ObtenerTenantAsync(ct)).Nombre);
}

internal sealed class ActualizarConfiguracionHandler(
    ContextoNegocio contexto,
    IConfiguracionRepositorio repo,
    IAuditoria auditoria,
    IUnidadDeTrabajo uow) : IRequestHandler<ActualizarConfiguracionCommand, ConfiguracionDto>
{
    public async Task<ConfiguracionDto> Handle(ActualizarConfiguracionCommand request, CancellationToken ct)
    {
        var d = request.Datos;
        var config = await contexto.ConfiguracionAsync(ct);
        var tenant = await repo.ObtenerTenantAsync(ct);
        config.Actualizar(new DatosConfiguracion(
            d.TasasDisponibles, d.PasoRedondeo, d.ZonaHoraria, d.PeriodoProrrogaFechaLibreMeses, d.DiasAvisoPrevio,
            d.PrestamistaNombre, d.PrestamistaDni, d.PrestamistaDireccion));
        tenant.Renombrar(d.NombreNegocio);
        auditoria.Registrar("ConfiguracionActualizada", "Configuracion", config.Id, new
        {
            tasas = config.TasasDisponibles,
            paso = config.PasoRedondeo,
            zona = config.ZonaHoraria,
            config.PeriodoProrrogaFechaLibreMeses,
            config.DiasAvisoPrevio,
        });
        await uow.GuardarCambiosAsync(ct);
        return config.ADto(tenant.Nombre);
    }
}

internal sealed class ListarPlantillasMensajeHandler(IConfiguracionRepositorio repo)
    : IRequestHandler<ListarPlantillasMensajeQuery, IReadOnlyList<PlantillaMensajeDto>>
{
    public async Task<IReadOnlyList<PlantillaMensajeDto>> Handle(ListarPlantillasMensajeQuery request, CancellationToken ct) =>
        [.. (await repo.PlantillasMensajeAsync(ct)).OrderBy(p => p.Tipo).Select(p => p.ADto())];
}

internal sealed class CambiarPlantillaMensajeHandler(IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<CambiarPlantillaMensajeCommand, PlantillaMensajeDto>
{
    public async Task<PlantillaMensajeDto> Handle(CambiarPlantillaMensajeCommand request, CancellationToken ct)
    {
        var plantilla = (await repo.PlantillasMensajeAsync(ct)).Single(p => p.Tipo == request.Tipo);
        plantilla.Cambiar(request.Contenido);
        auditoria.Registrar("PlantillaMensajeActualizada", "PlantillaMensaje", plantilla.Id, new { tipo = request.Tipo });
        await uow.GuardarCambiosAsync(ct);
        return plantilla.ADto();
    }
}

internal sealed class RestaurarPlantillaMensajeHandler(IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<RestaurarPlantillaMensajeCommand, PlantillaMensajeDto>
{
    public async Task<PlantillaMensajeDto> Handle(RestaurarPlantillaMensajeCommand request, CancellationToken ct)
    {
        var plantilla = (await repo.PlantillasMensajeAsync(ct)).Single(p => p.Tipo == request.Tipo);
        plantilla.Restaurar();
        auditoria.Registrar("PlantillaMensajeRestaurada", "PlantillaMensaje", plantilla.Id, new { tipo = request.Tipo });
        await uow.GuardarCambiosAsync(ct);
        return plantilla.ADto();
    }
}
