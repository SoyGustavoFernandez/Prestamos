using System.Globalization;
using FluentValidation;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Application.Prestamos;
using Prestamos.Domain.Common;
using Prestamos.Domain.Plantillas;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Pagos;

/// <summary>`EsReintento`: se devolvió el resultado de una operación ya registrada (HTTP 200 en vez de 201).</summary>
public sealed record Resultado<T>(T Valor, bool EsReintento);

public sealed record VistaPreviaPagoQuery(Guid PrestamoId, decimal Monto) : IRequest<PagoPreviewDto>;

public sealed record RegistrarPagoCommand(
    Guid PrestamoId,
    Guid IdempotencyKey,
    string Version,
    decimal Monto,
    DateOnly FechaPago,
    MedioPago? Medio,
    string? Nota) : IRequest<Resultado<PagoYPrestamoDto>>;

public sealed record AnularPagoCommand(Guid PrestamoId, Guid PagoId, string Motivo, string Version) : IRequest<PrestamoDetalleDto>;

public sealed record VistaPreviaProrrogaQuery(Guid PrestamoId, DateOnly? NuevaFechaVencimiento) : IRequest<ProrrogaPreviewDto>;

public sealed record ProrrogarCommand(
    Guid PrestamoId,
    Guid IdempotencyKey,
    string Version,
    DateOnly FechaPago,
    MedioPago? Medio,
    string? Nota,
    DateOnly? NuevaFechaVencimiento) : IRequest<Resultado<PagoYPrestamoDto>>;

public sealed record VistaPreviaLiquidacionQuery(Guid PrestamoId, DateOnly? FechaPago, CalculoInteres? CalculoInteres)
    : IRequest<LiquidacionPreviewDto>;

public sealed record LiquidarCommand(
    Guid PrestamoId,
    Guid IdempotencyKey,
    string Version,
    DateOnly FechaPago,
    MedioPago? Medio,
    string? Nota,
    CalculoInteres? CalculoInteres) : IRequest<Resultado<PagoYPrestamoDto>>;

public sealed record VistaPreviaRenovacionQuery(Guid PrestamoId, CondicionesInput Nuevo) : IRequest<RenovacionPreviewDto>;

public sealed record RenovarCommand(Guid PrestamoId, Guid IdempotencyKey, string Version, CondicionesInput Nuevo)
    : IRequest<Resultado<RenovacionDto>>;

public sealed record CorregirFechaCommand(Guid PrestamoId, Guid CuotaId, DateOnly NuevaFecha, string Motivo, string Version)
    : IRequest<PrestamoDetalleDto>;

public sealed record RecordatorioCommand(Guid PrestamoId, Guid CuotaId) : IRequest<RecordatorioDto>;

internal static class ReglasComunes
{
    public static IRuleBuilderOptions<T, string> Motivo<T>(this IRuleBuilder<T, string> regla) =>
        regla.NotEmpty().WithMessage("Indique el motivo.")
            .Must(m => m is null || m.Trim().Length is >= 3 and <= 250).WithMessage("Entre 3 y 250 caracteres.");

    public static IRuleBuilderOptions<T, string> VersionRequerida<T>(this IRuleBuilder<T, string> regla) =>
        regla.NotEmpty().WithMessage("Falta la versión del préstamo.");

    public static IRuleBuilderOptions<T, decimal> MontoPositivo<T>(this IRuleBuilder<T, decimal> regla) =>
        regla.Must(m => m > 0 && Dinero.Redondear(m) == m).WithMessage("Debe ser mayor a 0, con 2 decimales como máximo.");
}

internal sealed class VistaPreviaPagoValidator : AbstractValidator<VistaPreviaPagoQuery>
{
    public VistaPreviaPagoValidator() => RuleFor(x => x.Monto).MontoPositivo();
}

internal sealed class RegistrarPagoValidator : AbstractValidator<RegistrarPagoCommand>
{
    public RegistrarPagoValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithMessage("Falta la clave de idempotencia.");
        RuleFor(x => x.Version).VersionRequerida();
        RuleFor(x => x.Monto).MontoPositivo();
        RuleFor(x => x.FechaPago).NotEqual(default(DateOnly)).WithMessage("Indique la fecha del pago.");
        RuleFor(x => x.Medio).NotNull().WithMessage("Elija el medio de pago.")
            .NotEqual(MedioPago.LiquidacionRenovacion).WithMessage("Medio de pago no válido.");
        RuleFor(x => x.Nota).MaximumLength(500).WithMessage("Máximo 500 caracteres.");
    }
}

internal sealed class AnularPagoValidator : AbstractValidator<AnularPagoCommand>
{
    public AnularPagoValidator()
    {
        RuleFor(x => x.Motivo).Motivo();
        RuleFor(x => x.Version).VersionRequerida();
    }
}

internal sealed class ProrrogarValidator : AbstractValidator<ProrrogarCommand>
{
    public ProrrogarValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithMessage("Falta la clave de idempotencia.");
        RuleFor(x => x.Version).VersionRequerida();
        RuleFor(x => x.FechaPago).NotEqual(default(DateOnly)).WithMessage("Indique la fecha del pago.");
        RuleFor(x => x.Medio).NotNull().WithMessage("Elija el medio de pago.")
            .NotEqual(MedioPago.LiquidacionRenovacion).WithMessage("Medio de pago no válido.");
        RuleFor(x => x.Nota).MaximumLength(500).WithMessage("Máximo 500 caracteres.");
    }
}

internal sealed class LiquidarValidator : AbstractValidator<LiquidarCommand>
{
    public LiquidarValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithMessage("Falta la clave de idempotencia.");
        RuleFor(x => x.Version).VersionRequerida();
        RuleFor(x => x.FechaPago).NotEqual(default(DateOnly)).WithMessage("Indique la fecha del pago.");
        RuleFor(x => x.Medio).NotNull().WithMessage("Elija el medio de pago.")
            .NotEqual(MedioPago.LiquidacionRenovacion).WithMessage("Medio de pago no válido.");
        RuleFor(x => x.Nota).MaximumLength(500).WithMessage("Máximo 500 caracteres.");
    }
}

internal sealed class VistaPreviaRenovacionValidator : AbstractValidator<VistaPreviaRenovacionQuery>
{
    public VistaPreviaRenovacionValidator(ContextoNegocio c) =>
        RuleFor(x => x.Nuevo).NotNull().SetValidator(new CondicionesValidator<CondicionesInput>(c));
}

internal sealed class RenovarValidator : AbstractValidator<RenovarCommand>
{
    public RenovarValidator(ContextoNegocio c)
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithMessage("Falta la clave de idempotencia.");
        RuleFor(x => x.Version).VersionRequerida();
        RuleFor(x => x.Nuevo).NotNull().SetValidator(new CondicionesValidator<CondicionesInput>(c));
    }
}

internal sealed class CorregirFechaValidator : AbstractValidator<CorregirFechaCommand>
{
    public CorregirFechaValidator()
    {
        RuleFor(x => x.NuevaFecha).NotEqual(default(DateOnly)).WithMessage("Indique la nueva fecha.");
        RuleFor(x => x.Motivo).Motivo();
        RuleFor(x => x.Version).VersionRequerida();
    }
}

/// <summary>Carga el agregado y su cliente; comparte la lógica de reintentos idempotentes.</summary>
internal sealed class OperacionesPrestamo(
    ContextoNegocio contexto,
    IPrestamosRepositorio prestamos,
    IClientesRepositorio clientes,
    IUnidadDeTrabajo uow)
{
    public ContextoNegocio Contexto => contexto;

    public async Task<Prestamo> CargarAsync(Guid id, CancellationToken ct) =>
        await prestamos.ObtenerAsync(id, ct) ?? throw ApplicationError.NoEncontrado();

    public async Task<Domain.Clientes.Cliente> ClienteAsync(Prestamo p, CancellationToken ct) =>
        await clientes.ObtenerAsync(p.ClienteId, ct) ?? throw ApplicationError.NoEncontrado();

    public async Task<PrestamoDetalleDto> DetalleAsync(Prestamo p, CancellationToken ct) =>
        p.ADetalle(await ClienteAsync(p, ct), await contexto.HoyAsync(ct));

    /// <summary>Operación ya registrada con esa clave: la devuelve; con otros datos o préstamo, 409.</summary>
    public async Task<Pago?> BuscarReintentoAsync(Guid prestamoId, Guid clave, string huella, CancellationToken ct)
    {
        var existente = await prestamos.BuscarPagoPorClaveAsync(clave, ct);
        if (existente is null)
        {
            return null;
        }

        return existente.PrestamoId == prestamoId && existente.IdempotencyHuella == huella
            ? existente
            : throw Util.IdempotenciaConflicto();
    }

    /// <summary>
    /// Exige la versión. Si no coincide pero otra petición con la misma clave ya registró la operación,
    /// devuelve esa operación (para responder como reintento) en vez de un conflicto.
    /// </summary>
    public async Task<Pago?> VerificarVersionAsync(Prestamo prestamo, string version, Guid clave, string huella, CancellationToken ct)
    {
        if (version == Util.Version(prestamo.RowVersion))
        {
            return null;
        }

        uow.Descartar();
        return await BuscarReintentoAsync(prestamo.Id, clave, huella, ct) ?? throw Util.Concurrencia();
    }

    /// <summary>
    /// Guarda. Si otra petición con la misma clave ganó la carrera, devuelve su pago para responder como reintento.
    /// </summary>
    public async Task<Pago?> GuardarAsync(Guid prestamoId, Guid clave, string huella, CancellationToken ct)
    {
        try
        {
            await uow.GuardarCambiosAsync(ct);
            return null;
        }
        catch (Exception e) when (e is ConcurrenciaException or ViolacionUnicaException)
        {
            uow.Descartar();
            return await BuscarReintentoAsync(prestamoId, clave, huella, ct) ?? throw Util.Concurrencia();
        }
    }

    public async Task<PagoYPrestamoDto> PagoYPrestamoAsync(Guid prestamoId, Guid pagoId, CancellationToken ct)
    {
        var prestamo = await CargarAsync(prestamoId, ct);
        return new PagoYPrestamoDto(prestamo.Pagos.Single(x => x.Id == pagoId).ADto(prestamo), await DetalleAsync(prestamo, ct));
    }

    public async Task GuardarSimpleAsync(CancellationToken ct)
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

internal sealed class VistaPreviaPagoHandler(OperacionesPrestamo ops) : IRequestHandler<VistaPreviaPagoQuery, PagoPreviewDto>
{
    public async Task<PagoPreviewDto> Handle(VistaPreviaPagoQuery request, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(request.PrestamoId, ct);
        var lineas = prestamo.PrevisualizarPago(request.Monto);
        var antes = prestamo.SaldoPendiente;
        return new PagoPreviewDto(
            request.Monto, antes, antes - request.Monto, antes == request.Monto,
            [.. lineas.Select(l => new AplicacionPreviewDto(
                l.Cuota.Id, l.Cuota.Numero, l.Cuota.FechaVencimiento, l.SaldoAntes, l.Interes, l.Capital,
                l.SaldoDespues, l.EstadoResultante))]);
    }
}

internal sealed class RegistrarPagoHandler(OperacionesPrestamo ops, IAuditoria auditoria)
    : IRequestHandler<RegistrarPagoCommand, Resultado<PagoYPrestamoDto>>
{
    public async Task<Resultado<PagoYPrestamoDto>> Handle(RegistrarPagoCommand r, CancellationToken ct)
    {
        var huella = Util.Huella("pago", r.PrestamoId, r.Monto, r.FechaPago, r.Medio, r.Nota?.Trim());
        if (await ops.BuscarReintentoAsync(r.PrestamoId, r.IdempotencyKey, huella, ct) is { } previo)
        {
            return new(await ops.PagoYPrestamoAsync(r.PrestamoId, previo.Id, ct), true);
        }

        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        if (await ops.VerificarVersionAsync(prestamo, r.Version, r.IdempotencyKey, huella, ct) is { } repetido)
        {
            return new(await ops.PagoYPrestamoAsync(r.PrestamoId, repetido.Id, ct), true);
        }

        var hoy = await ops.Contexto.HoyAsync(ct);
        var pago = prestamo.RegistrarPago(
            r.Monto, r.FechaPago, r.Medio!.Value, r.Nota, hoy, ops.Contexto.Ahora, new Idempotencia(r.IdempotencyKey, huella));
        auditoria.Registrar("PagoRegistrado", "Pago", pago.Id, new { prestamo = prestamo.Codigo, r.Monto, r.FechaPago, medio = r.Medio });

        var carrera = await ops.GuardarAsync(r.PrestamoId, r.IdempotencyKey, huella, ct);
        return new(await ops.PagoYPrestamoAsync(r.PrestamoId, (carrera ?? pago).Id, ct), carrera is not null);
    }
}

internal sealed class AnularPagoHandler(OperacionesPrestamo ops, ITenantActual tenant, IAuditoria auditoria)
    : IRequestHandler<AnularPagoCommand, PrestamoDetalleDto>
{
    public async Task<PrestamoDetalleDto> Handle(AnularPagoCommand r, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        Util.ExigirVersion(prestamo, r.Version);
        if (prestamo.Pagos.All(p => p.Id != r.PagoId))
        {
            throw ApplicationError.NoEncontrado();
        }

        prestamo.AnularPago(r.PagoId, r.Motivo, tenant.UsuarioId, ops.Contexto.Ahora);
        auditoria.Registrar("PagoAnulado", "Pago", r.PagoId, new { prestamo = prestamo.Codigo, motivo = r.Motivo.Trim() });
        await ops.GuardarSimpleAsync(ct);
        return await ops.DetalleAsync(prestamo, ct);
    }
}

internal sealed class VistaPreviaProrrogaHandler(OperacionesPrestamo ops)
    : IRequestHandler<VistaPreviaProrrogaQuery, ProrrogaPreviewDto>
{
    public async Task<ProrrogaPreviewDto> Handle(VistaPreviaProrrogaQuery r, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        var meses = (await ops.Contexto.ConfiguracionAsync(ct)).PeriodoProrrogaFechaLibreMeses;
        var v = prestamo.VistaPreviaProrroga(r.NuevaFechaVencimiento, meses);
        return new ProrrogaPreviewDto(
            v.Monto,
            new CuotaActualDto(v.CuotaActual.Id, v.CuotaActual.Numero, v.CuotaActual.FechaVencimiento),
            new NuevaCuotaDto(v.NumeroNuevo, v.NuevaFecha, v.CuotaActual.Monto, v.CuotaActual.MontoCapital, v.CuotaActual.MontoInteres),
            v.FechaEditable);
    }
}

internal sealed class ProrrogarHandler(OperacionesPrestamo ops, IAuditoria auditoria)
    : IRequestHandler<ProrrogarCommand, Resultado<PagoYPrestamoDto>>
{
    public async Task<Resultado<PagoYPrestamoDto>> Handle(ProrrogarCommand r, CancellationToken ct)
    {
        var huella = Util.Huella("prorroga", r.PrestamoId, r.FechaPago, r.Medio, r.Nota?.Trim(), r.NuevaFechaVencimiento);
        if (await ops.BuscarReintentoAsync(r.PrestamoId, r.IdempotencyKey, huella, ct) is { } previo)
        {
            return new(await ops.PagoYPrestamoAsync(r.PrestamoId, previo.Id, ct), true);
        }

        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        if (await ops.VerificarVersionAsync(prestamo, r.Version, r.IdempotencyKey, huella, ct) is { } repetido)
        {
            return new(await ops.PagoYPrestamoAsync(r.PrestamoId, repetido.Id, ct), true);
        }

        var config = await ops.Contexto.ConfiguracionAsync(ct);
        var pago = prestamo.Prorrogar(
            r.FechaPago, r.Medio!.Value, r.Nota, r.NuevaFechaVencimiento, config.PeriodoProrrogaFechaLibreMeses,
            await ops.Contexto.HoyAsync(ct), ops.Contexto.Ahora, new Idempotencia(r.IdempotencyKey, huella));
        auditoria.Registrar("PrestamoProrrogado", "Prestamo", prestamo.Id, new { prestamo.Codigo, interes = pago.Monto, prestamo.NumeroProrrogas });

        var carrera = await ops.GuardarAsync(r.PrestamoId, r.IdempotencyKey, huella, ct);
        return new(await ops.PagoYPrestamoAsync(r.PrestamoId, (carrera ?? pago).Id, ct), carrera is not null);
    }
}

internal sealed class VistaPreviaLiquidacionHandler(OperacionesPrestamo ops)
    : IRequestHandler<VistaPreviaLiquidacionQuery, LiquidacionPreviewDto>
{
    public async Task<LiquidacionPreviewDto> Handle(VistaPreviaLiquidacionQuery r, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        var hoy = await ops.Contexto.HoyAsync(ct);
        var v = prestamo.VistaPreviaLiquidacion(r.FechaPago ?? hoy, r.CalculoInteres ?? CalculoInteres.MesCompleto, hoy);
        return new LiquidacionPreviewDto(
            v.SaldoVencido, v.InteresMes, v.Capital, v.InteresAdelantado, v.Monto, v.InteresPerdonado,
            v.PeriodoDesde, v.PeriodoHasta, v.DiasTranscurridos, v.DiasPeriodo);
    }
}

internal sealed class LiquidarHandler(OperacionesPrestamo ops, IAuditoria auditoria)
    : IRequestHandler<LiquidarCommand, Resultado<PagoYPrestamoDto>>
{
    public async Task<Resultado<PagoYPrestamoDto>> Handle(LiquidarCommand r, CancellationToken ct)
    {
        var calculo = r.CalculoInteres ?? CalculoInteres.MesCompleto;
        var huella = Util.Huella("liquidacion", r.PrestamoId, r.FechaPago, r.Medio, r.Nota?.Trim(), calculo);
        if (await ops.BuscarReintentoAsync(r.PrestamoId, r.IdempotencyKey, huella, ct) is { } previo)
        {
            return new(await ops.PagoYPrestamoAsync(r.PrestamoId, previo.Id, ct), true);
        }

        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        if (await ops.VerificarVersionAsync(prestamo, r.Version, r.IdempotencyKey, huella, ct) is { } repetido)
        {
            return new(await ops.PagoYPrestamoAsync(r.PrestamoId, repetido.Id, ct), true);
        }

        var pago = prestamo.Liquidar(
            r.FechaPago, r.Medio!.Value, r.Nota, calculo, await ops.Contexto.HoyAsync(ct), ops.Contexto.Ahora,
            new Idempotencia(r.IdempotencyKey, huella));
        auditoria.Registrar("PrestamoLiquidado", "Prestamo", prestamo.Id, new
        {
            prestamo.Codigo,
            pago.Monto,
            interesPerdonado = pago.InteresCondonado,
            r.FechaPago,
            calculo = calculo.ToString(),
        });

        var carrera = await ops.GuardarAsync(r.PrestamoId, r.IdempotencyKey, huella, ct);
        return new(await ops.PagoYPrestamoAsync(r.PrestamoId, (carrera ?? pago).Id, ct), carrera is not null);
    }
}

internal sealed class VistaPreviaRenovacionHandler(OperacionesPrestamo ops)
    : IRequestHandler<VistaPreviaRenovacionQuery, RenovacionPreviewDto>
{
    public async Task<RenovacionPreviewDto> Handle(VistaPreviaRenovacionQuery r, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        var config = await ops.Contexto.ConfiguracionAsync(ct);
        if (r.Nuevo.TipoInteres == TipoInteres.Tasa)
        {
            config.ExigirTasa(r.Nuevo.TasaInteres!.Value);
        }

        var condiciones = r.Nuevo.ADominio(config.PasoRedondeo);
        var (saldo, efectivo) = prestamo.CalcularRenovacion(condiciones.Capital);
        return new RenovacionPreviewDto(saldo, efectivo, Cronograma.Generar(condiciones).ADto(efectivo, condiciones.EsPagoUnico()));
    }
}

internal sealed class RenovarHandler(
    OperacionesPrestamo ops,
    IPrestamosRepositorio prestamos,
    IAuditoria auditoria) : IRequestHandler<RenovarCommand, Resultado<RenovacionDto>>
{
    public async Task<Resultado<RenovacionDto>> Handle(RenovarCommand r, CancellationToken ct)
    {
        var huella = Util.Huella("renovacion", r.PrestamoId, r.Nuevo.Capital, r.Nuevo.TipoInteres, r.Nuevo.TasaInteres,
            r.Nuevo.TotalManual, r.Nuevo.Modalidad, r.Nuevo.ReglaMensual, r.Nuevo.DiaPagoMensual, r.Nuevo.NumeroCuotas,
            r.Nuevo.MontoCuotaManual, r.Nuevo.FechaEntrega, r.Nuevo.FechaPrimeraCuota, r.Nuevo.Notas?.Trim(),
            r.Nuevo.FormaPagoCapital ?? FormaPagoCapital.Repartido);
        if (await ops.BuscarReintentoAsync(r.PrestamoId, r.IdempotencyKey, huella, ct) is { } previo)
        {
            return new(await ResultadoAsync(r.PrestamoId, previo.PrestamoGeneradoId!.Value, ct), true);
        }

        var anterior = await ops.CargarAsync(r.PrestamoId, ct);
        if (await ops.VerificarVersionAsync(anterior, r.Version, r.IdempotencyKey, huella, ct) is { } repetido)
        {
            return new(await ResultadoAsync(r.PrestamoId, repetido.PrestamoGeneradoId!.Value, ct), true);
        }

        var cliente = await ops.ClienteAsync(anterior, ct);
        cliente.ExigirActivo();
        var config = await ops.Contexto.ConfiguracionAsync(ct);
        if (r.Nuevo.TipoInteres == TipoInteres.Tasa)
        {
            config.ExigirTasa(r.Nuevo.TasaInteres!.Value);
        }

        var condiciones = r.Nuevo.ADominio(config.PasoRedondeo);
        anterior.CalcularRenovacion(condiciones.Capital); // falla antes de gastar un correlativo
        Cronograma.Generar(condiciones);
        var nuevo = anterior.Renovar(
            await prestamos.SiguienteCodigoAsync(ct), condiciones, r.Nuevo.Notas, ops.Contexto.Ahora,
            new Idempotencia(r.IdempotencyKey, huella));
        prestamos.Agregar(nuevo);
        auditoria.Registrar("PrestamoRenovado", "Prestamo", anterior.Id, new
        {
            anterior = anterior.Codigo,
            nuevo = nuevo.Codigo,
            saldo = nuevo.Capital - nuevo.EfectivoEntregado,
            efectivo = nuevo.EfectivoEntregado,
        });

        var carrera = await ops.GuardarAsync(r.PrestamoId, r.IdempotencyKey, huella, ct);
        return new(await ResultadoAsync(r.PrestamoId, (carrera?.PrestamoGeneradoId) ?? nuevo.Id, ct), carrera is not null);
    }

    private async Task<RenovacionDto> ResultadoAsync(Guid anteriorId, Guid nuevoId, CancellationToken ct)
    {
        var anterior = await ops.CargarAsync(anteriorId, ct);
        var nuevo = await ops.CargarAsync(nuevoId, ct);
        return new RenovacionDto(await ops.DetalleAsync(anterior, ct), await ops.DetalleAsync(nuevo, ct));
    }
}

internal sealed class CorregirFechaHandler(OperacionesPrestamo ops, IAuditoria auditoria)
    : IRequestHandler<CorregirFechaCommand, PrestamoDetalleDto>
{
    public async Task<PrestamoDetalleDto> Handle(CorregirFechaCommand r, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        Util.ExigirVersion(prestamo, r.Version);
        var cuota = prestamo.Cuotas.SingleOrDefault(c => c.Id == r.CuotaId) ?? throw ApplicationError.NoEncontrado();
        var anterior = prestamo.CorregirFecha(r.CuotaId, r.NuevaFecha, r.Motivo, ops.Contexto.Ahora);
        auditoria.Registrar("FechaCorregida", "Cuota", cuota.Id, new
        {
            prestamo = prestamo.Codigo,
            cuota.Numero,
            fechaAnterior = anterior,
            fechaNueva = r.NuevaFecha,
            motivo = r.Motivo.Trim(),
        });
        await ops.GuardarSimpleAsync(ct);
        return await ops.DetalleAsync(prestamo, ct);
    }
}

internal sealed class RecordatorioHandler(
    OperacionesPrestamo ops,
    IConfiguracionRepositorio configuraciones) : IRequestHandler<RecordatorioCommand, RecordatorioDto>
{
    public async Task<RecordatorioDto> Handle(RecordatorioCommand r, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(r.PrestamoId, ct);
        var cuota = prestamo.Cuotas.SingleOrDefault(c => c.Id == r.CuotaId) ?? throw ApplicationError.NoEncontrado();
        if (cuota.Saldo <= 0)
        {
            throw new DomainException("cuota_sin_saldo", "La cuota no tiene saldo pendiente.");
        }

        var cliente = await ops.ClienteAsync(prestamo, ct);
        var hoy = await ops.Contexto.HoyAsync(ct);
        var tipo = PlantillaMensaje.TipoPara(cuota.FechaVencimiento, hoy);
        var plantilla = (await configuraciones.PlantillasMensajeAsync(ct)).Single(p => p.Tipo == tipo);

        var inv = CultureInfo.InvariantCulture;
        var mensaje = Marcadores.Reemplazar(plantilla.Contenido, new Dictionary<string, string>
        {
            ["Cliente.Nombre"] = cliente.NombreCompleto,
            ["Cuota.Monto"] = Dinero.Formatear(cuota.Monto),
            ["Cuota.Saldo"] = Dinero.Formatear(cuota.Saldo),
            ["Cuota.Fecha"] = cuota.FechaVencimiento.ToString("dd/MM/yyyy", inv),
            ["Cuota.Numero"] = cuota.Numero.ToString(inv),
            ["Prestamo.NumeroCuotas"] = prestamo.TotalCuotas.ToString(inv),
            ["Prestamo.SaldoTotal"] = Dinero.Formatear(prestamo.SaldoPendiente),
            ["DiasAtraso"] = cuota.DiasAtraso(hoy).ToString(inv),
        });

        prestamo.RegistrarRecordatorio(cuota, ops.Contexto.Ahora);
        await ops.GuardarSimpleAsync(ct);
        return new RecordatorioDto(tipo, mensaje, cliente.Telefono, $"https://wa.me/{cliente.Telefono}?text={Uri.EscapeDataString(mensaje)}");
    }
}
