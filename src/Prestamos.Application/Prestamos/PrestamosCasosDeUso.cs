using FluentValidation;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Common;
using Prestamos.Domain.Prestamos;

namespace Prestamos.Application.Prestamos;

public sealed record VistaPreviaCronogramaQuery : CondicionesInput, IRequest<CronogramaPreviewDto>;

public sealed record CrearPrestamoCommand : CondicionesInput, IRequest<PrestamoDetalleDto>
{
    public Guid ClienteId { get; init; }
}

public sealed record ListarPrestamosQuery(
    IReadOnlyList<EstadoPrestamo> Estados,
    Guid? ClienteId,
    Modalidad? Modalidad,
    bool? Atrasado,
    string? Codigo,
    int? Page,
    int? PageSize) : IRequest<Paginado<PrestamoResumenDto>>;

public sealed record ObtenerPrestamoQuery(Guid Id) : IRequest<PrestamoDetalleDto>;

public sealed record AnularPrestamoCommand(Guid Id, string Motivo, string Version) : IRequest<PrestamoDetalleDto>;

/// <summary>Validación de RN-02 a RN-04 con mensajes en español y claves de campo del contrato.</summary>
internal class CondicionesValidator<T> : AbstractValidator<T>
    where T : CondicionesInput
{
    public CondicionesValidator(ContextoNegocio contexto)
    {
        RuleFor(x => x.Capital)
            .Must(c => c > 0 && c <= Cronograma.CapitalMaximo).WithMessage("Debe ser mayor a 0 y como máximo 10,000,000.")
            .Must(DosDecimales).WithMessage("Use como máximo 2 decimales.");
        RuleFor(x => x.TipoInteres).NotNull().WithMessage("Elija el tipo de interés.");
        RuleFor(x => x.Modalidad).NotNull().WithMessage("Elija la modalidad.");

        When(x => x.TipoInteres == TipoInteres.Tasa, () =>
            RuleFor(x => x.TasaInteres).NotNull().WithMessage("Elija la tasa.")
                .Must(t => t is > 0 and <= 10).WithMessage("La tasa debe ser mayor a 0."));
        When(x => x.TipoInteres == TipoInteres.Manual, () =>
            RuleFor(x => x.TotalManual).NotNull().WithMessage("Ingrese el total a devolver.")
                .Must((x, t) => t >= x.Capital).WithMessage("El total no puede ser menor que el capital.")
                .Must(t => t is null || t <= ImporteMaximo).WithMessage("El total es demasiado grande.")
                .Must(t => t is null || DosDecimales(t.Value)).WithMessage("Use como máximo 2 decimales."));
        RuleFor(x => x.MontoCuotaManual)
            .Must(m => m is null || (m > 0 && DosDecimales(m.Value))).WithMessage("Debe ser mayor a 0, con 2 decimales como máximo.")
            .Must((x, m) => m is null || x.TipoInteres == TipoInteres.Manual)
            .WithMessage("El monto de cuota solo se puede indicar con total manual.")
            .Must(m => m is null || m <= ImporteMaximo).WithMessage("El monto es demasiado grande.");

        When(x => x.FormaPagoCapital == FormaPagoCapital.AlFinal, () =>
        {
            RuleFor(x => x.FormaPagoCapital)
                .Must((x, _) => x.Modalidad == Modalidad.Mensual).WithMessage("Pagar el capital al final solo se permite en la modalidad mensual.")
                .Must((x, _) => x.TipoInteres == TipoInteres.Tasa).WithMessage("Pagar el capital al final exige interés por tasa (mensual).");
            RuleFor(x => x.NumeroCuotas).GreaterThanOrEqualTo(2)
                .WithMessage("Para pagar el capital al final se necesitan al menos 2 cuotas.");
        });

        RuleFor(x => x.NumeroCuotas).InclusiveBetween(1, Cronograma.CuotasMaximas)
            .WithMessage("Debe estar entre 1 y 730.");
        When(x => x.Modalidad == Modalidad.FechaLibre, () =>
            RuleFor(x => x.NumeroCuotas).Equal(1).WithMessage("La fecha libre tiene una sola cuota."));

        When(x => x.Modalidad == Modalidad.Mensual, () =>
        {
            RuleFor(x => x.ReglaMensual).NotNull().WithMessage("Elija día fijo o fin de mes.");
            When(x => x.ReglaMensual == ReglaMensual.DiaFijo, () =>
                RuleFor(x => x.DiaPagoMensual).NotNull().WithMessage("Indique el día de pago.")
                    .InclusiveBetween(1, 31).WithMessage("Debe estar entre 1 y 31."));
        });

        RuleFor(x => x.FechaEntrega).MustAsync(async (fecha, ct) => fecha != default && fecha <= await contexto.HoyAsync(ct))
            .WithMessage("La fecha de entrega no puede ser futura.");

        When(x => x.Modalidad == Modalidad.FechaLibre, () =>
            RuleFor(x => x.FechaPrimeraCuota).NotNull().WithMessage("Indique la fecha de pago.")
                .Must((x, f) => f > x.FechaEntrega).WithMessage("Debe ser posterior a la fecha de entrega."));
        When(x => x.Modalidad is Modalidad.Diario or Modalidad.Semanal && x.FechaPrimeraCuota is not null, () =>
            RuleFor(x => x.FechaPrimeraCuota).Must((x, f) => f >= x.FechaEntrega)
                .WithMessage("No puede ser anterior a la entrega."));
        When(x => x.Modalidad == Modalidad.Mensual && x.FechaPrimeraCuota is not null && x.ReglaMensual is not null
                  && (x.ReglaMensual == ReglaMensual.FinDeMes || x.DiaPagoMensual is >= 1 and <= 31), () =>
            RuleFor(x => x.FechaPrimeraCuota).Must((x, f) =>
                    Cronograma.EnMes(f!.Value, x.ReglaMensual!.Value, x.DiaPagoMensual) >= x.FechaEntrega)
                .WithMessage("La primera cuota no puede ser anterior a la entrega."));
        RuleFor(x => x.Notas).MaximumLength(1000).WithMessage("Máximo 1000 caracteres.");
    }

    /// <summary>Capital máximo con la tasa máxima (1000 %).</summary>
    private const decimal ImporteMaximo = Cronograma.CapitalMaximo * 11;

    private static bool DosDecimales(decimal valor) => Dinero.Redondear(valor) == valor;
}

internal sealed class VistaPreviaCronogramaValidator(ContextoNegocio c) : CondicionesValidator<VistaPreviaCronogramaQuery>(c);

internal sealed class CrearPrestamoValidator : CondicionesValidator<CrearPrestamoCommand>
{
    public CrearPrestamoValidator(ContextoNegocio c)
        : base(c) => RuleFor(x => x.ClienteId).NotEmpty().WithMessage("Elija el cliente.");
}

internal sealed class ListarPrestamosValidator : AbstractValidator<ListarPrestamosQuery>
{
    public ListarPrestamosValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, Util.PaginaNumeroMaximo).When(x => x.Page is not null)
            .WithMessage("Debe estar entre 1 y 1,000,000.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, Util.PaginaMaxima).When(x => x.PageSize is not null)
            .WithMessage("Debe estar entre 1 y 100.");
    }
}

internal sealed class AnularPrestamoValidator : AbstractValidator<AnularPrestamoCommand>
{
    public AnularPrestamoValidator()
    {
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("Indique el motivo.")
            .Must(m => m is null || m.Trim().Length is >= 3 and <= 250).WithMessage("Entre 3 y 250 caracteres.");
        RuleFor(x => x.Version).NotEmpty().WithMessage("Falta la versión.");
    }
}

internal sealed class VistaPreviaCronogramaHandler(ContextoNegocio contexto)
    : IRequestHandler<VistaPreviaCronogramaQuery, CronogramaPreviewDto>
{
    public async Task<CronogramaPreviewDto> Handle(VistaPreviaCronogramaQuery request, CancellationToken ct)
    {
        var config = await contexto.ConfiguracionAsync(ct);
        if (request.TipoInteres == TipoInteres.Tasa)
        {
            config.ExigirTasa(request.TasaInteres!.Value);
        }

        var condiciones = request.ADominio(config.PasoRedondeo);
        return Cronograma.Generar(condiciones).ADto(condiciones.Capital, condiciones.EsPagoUnico());
    }
}

internal sealed class CrearPrestamoHandler(
    ContextoNegocio contexto,
    IClientesRepositorio clientes,
    IPrestamosRepositorio prestamos,
    IAuditoria auditoria,
    IControlPlan plan,
    IUnidadDeTrabajo uow) : IRequestHandler<CrearPrestamoCommand, PrestamoDetalleDto>
{
    public async Task<PrestamoDetalleDto> Handle(CrearPrestamoCommand request, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerAsync(request.ClienteId, ct) ?? throw ApplicationError.NoEncontrado();
        cliente.ExigirActivo();
        await plan.ExigirAsync(RecursoPlan.PrestamoActivo, ct);
        var config = await contexto.ConfiguracionAsync(ct);
        if (request.TipoInteres == TipoInteres.Tasa)
        {
            config.ExigirTasa(request.TasaInteres!.Value);
        }

        var condiciones = request.ADominio(config.PasoRedondeo);
        Cronograma.Generar(condiciones); // falla antes de gastar un correlativo

        var prestamo = Prestamo.Crear(await prestamos.SiguienteCodigoAsync(ct), cliente.Id, condiciones, request.Notas, contexto.Ahora);
        prestamos.Agregar(prestamo);
        auditoria.Registrar("PrestamoCreado", "Prestamo", prestamo.Id, new
        {
            prestamo.Codigo,
            prestamo.Capital,
            prestamo.Total,
            prestamo.Modalidad,
            prestamo.NumeroCuotas,
        });
        await uow.GuardarCambiosAsync(ct);
        return prestamo.ADetalle(cliente, await contexto.HoyAsync(ct));
    }
}

internal sealed class ListarPrestamosHandler(ContextoNegocio contexto, IConsultas consultas)
    : IRequestHandler<ListarPrestamosQuery, Paginado<PrestamoResumenDto>>
{
    public async Task<Paginado<PrestamoResumenDto>> Handle(ListarPrestamosQuery r, CancellationToken ct) =>
        await consultas.ListarPrestamosAsync(
            new FiltroPrestamos(r.Estados, r.ClienteId, r.Modalidad, r.Atrasado, r.Codigo, r.Page ?? 1, r.PageSize ?? 20),
            await contexto.HoyAsync(ct),
            ct);
}

internal sealed class ObtenerPrestamoHandler(
    ContextoNegocio contexto,
    IPrestamosRepositorio prestamos,
    IClientesRepositorio clientes) : IRequestHandler<ObtenerPrestamoQuery, PrestamoDetalleDto>
{
    public async Task<PrestamoDetalleDto> Handle(ObtenerPrestamoQuery request, CancellationToken ct)
    {
        var prestamo = await prestamos.ObtenerAsync(request.Id, ct) ?? throw ApplicationError.NoEncontrado();
        var cliente = await clientes.ObtenerAsync(prestamo.ClienteId, ct) ?? throw ApplicationError.NoEncontrado();
        return prestamo.ADetalle(cliente, await contexto.HoyAsync(ct));
    }
}

internal sealed class AnularPrestamoHandler(
    ContextoNegocio contexto,
    ITenantActual tenant,
    IPrestamosRepositorio prestamos,
    IClientesRepositorio clientes,
    IAuditoria auditoria,
    IUnidadDeTrabajo uow) : IRequestHandler<AnularPrestamoCommand, PrestamoDetalleDto>
{
    public async Task<PrestamoDetalleDto> Handle(AnularPrestamoCommand request, CancellationToken ct)
    {
        var prestamo = await prestamos.ObtenerAsync(request.Id, ct) ?? throw ApplicationError.NoEncontrado();
        Util.ExigirVersion(prestamo, request.Version);
        prestamo.Anular(request.Motivo, contexto.Ahora);

        if (prestamo.PrestamoOrigenId is { } origenId)
        {
            // Anular una renovación reactiva el préstamo anterior en la misma transacción (D-F05).
            var anterior = await prestamos.ObtenerAsync(origenId, ct) ?? throw ApplicationError.NoEncontrado();
            anterior.RevertirRenovacion(prestamo.Id, tenant.UsuarioId, contexto.Ahora);
            auditoria.Registrar("RenovacionRevertida", "Prestamo", anterior.Id, new { nuevo = prestamo.Codigo });
        }

        auditoria.Registrar("PrestamoAnulado", "Prestamo", prestamo.Id, new { prestamo.Codigo, motivo = request.Motivo.Trim() });
        await Guardar(uow, ct);
        var cliente = await clientes.ObtenerAsync(prestamo.ClienteId, ct) ?? throw ApplicationError.NoEncontrado();
        return prestamo.ADetalle(cliente, await contexto.HoyAsync(ct));
    }

    internal static async Task Guardar(IUnidadDeTrabajo uow, CancellationToken ct)
    {
        try
        {
            await uow.GuardarCambiosAsync(ct);
        }
        catch (ConcurrenciaException)
        {
            throw Util.Concurrencia();
        }
    }
}
