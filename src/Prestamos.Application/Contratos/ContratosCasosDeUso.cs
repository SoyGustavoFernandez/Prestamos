using System.Globalization;
using FluentValidation;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;
using Prestamos.Application.Dtos;
using Prestamos.Application.Mediator;
using Prestamos.Application.Pagos;
using Prestamos.Application.Prestamos;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Common;
using Prestamos.Domain.Plantillas;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;

namespace Prestamos.Application.Contratos;

public sealed record ArchivoDescarga(Stream Contenido, string ContentType, string NombreArchivo);

public sealed record ObtenerPlantillaContratoQuery : IRequest<PlantillaContratoDto>;

public sealed record GuardarPlantillaContratoCommand(string Contenido) : IRequest<PlantillaContratoDto>;

public sealed record ListarVersionesContratoQuery : IRequest<IReadOnlyList<VersionPlantillaDto>>;

public sealed record RestaurarPlantillaContratoCommand : IRequest<PlantillaContratoDto>;

public sealed record VistaPreviaPlantillaContratoQuery(string Contenido) : IRequest<byte[]>;

public sealed record GenerarContratoCommand(Guid PrestamoId) : IRequest<ContratoDto>;

public sealed record AdjuntarContratoFirmadoCommand(Guid PrestamoId, byte[] Contenido) : IRequest<ContratoDto>;

public sealed record DescargarContratoQuery(Guid PrestamoId, bool Firmado) : IRequest<ArchivoDescarga>;

internal static class ContenidoPlantilla
{
    public static void Validar<T>(IRuleBuilder<T, string> regla) =>
        regla.NotEmpty().WithMessage("Escriba el contrato.")
            .MaximumLength(PlantillaContrato.ContenidoMaximo).WithMessage("Máximo 20,000 caracteres.")
            .Must(c => !Marcadores.Desconocidos(c ?? string.Empty, Marcadores.NombresContrato).Any())
            .WithMessage("El contrato tiene un dato entre llaves que no existe. Bórrelo y use «Insertar dato».")
            .Must(c => (c ?? string.Empty).Split('\n')
                .All(l => !l.Contains("{{Cronograma}}", StringComparison.Ordinal) || l.Trim() == "{{Cronograma}}"))
            .WithMessage("La tabla de cuotas debe ir sola en una línea.")
            // Cada aparición repite hasta 730 filas: sin tope, una plantilla agota la memoria al generar el PDF.
            .Must(c => Marcadores.Veces(c ?? string.Empty, Marcadores.Cronograma) <= Marcadores.CronogramaMaximo)
            .WithMessage("La tabla de cuotas puede usarse como máximo 3 veces.");
}

internal sealed class GuardarPlantillaContratoValidator : AbstractValidator<GuardarPlantillaContratoCommand>
{
    public GuardarPlantillaContratoValidator() => ContenidoPlantilla.Validar(RuleFor(x => x.Contenido));
}

internal sealed class VistaPreviaPlantillaValidator : AbstractValidator<VistaPreviaPlantillaContratoQuery>
{
    public VistaPreviaPlantillaValidator() => ContenidoPlantilla.Validar(RuleFor(x => x.Contenido));
}

internal static class ContratoMapeo
{
    public static PlantillaContratoDto ADto(this PlantillaContrato p) => new(
        p.Version, p.Contenido, p.ModificadoEn ?? p.CreadoEn,
        [.. Marcadores.Contrato.Select(m => new MarcadorDto("{{" + m.Marcador + "}}", m.Descripcion))]);

    public static (IReadOnlyDictionary<string, string> Valores, IReadOnlyList<FilaCronograma> Filas) Armar(
        Prestamo p, Cliente c, ConfiguracionTenant config, DateOnly hoy)
    {
        var inv = CultureInfo.InvariantCulture;
        string F(DateOnly d) => d.ToString("dd/MM/yyyy", inv);
        var cuotas = p.Cuotas.Where(x => x.Estado != EstadoCuota.Anulada).OrderBy(x => x.Numero).ToList();
        var alFinal = p.FormaPagoCapital == FormaPagoCapital.AlFinal;
        var tasa = p.TipoInteres switch
        {
            TipoInteres.Tasa => (p.TasaInteres!.Value * 100).ToString("0.##", inv) + (alFinal ? "% mensual" : "%"),
            TipoInteres.SinInteres => "0%",
            _ => "interés pactado",
        };
        var valores = new Dictionary<string, string>
        {
            ["Cliente.Nombre"] = c.NombreCompleto,
            ["Cliente.DNI"] = c.Dni ?? "—",
            ["Cliente.Direccion"] = c.Direccion ?? "—",
            ["Prestamo.Capital"] = Dinero.Formatear(p.Capital),
            ["Prestamo.CapitalEnLetras"] = NumeroEnLetras.Soles(p.Capital),
            ["Prestamo.Total"] = Dinero.Formatear(p.Total),
            ["Prestamo.TasaInteres"] = tasa,
            ["Prestamo.Modalidad"] = p.Modalidad == Modalidad.FechaLibre ? "Fecha libre"
                : alFinal ? "Mensual (solo interés; capital al final)"
                : p.Modalidad.ToString(),
            ["Prestamo.NumeroCuotas"] = cuotas.Count.ToString(inv),
            ["Prestamo.MontoCuota"] = Dinero.Formatear(cuotas.Count > 0 ? cuotas[0].Monto : 0)
                + (alFinal && cuotas.Count > 0 ? $" (la última, S/ {Dinero.Formatear(cuotas[^1].Monto)})" : string.Empty),
            ["Prestamo.FechaEntrega"] = F(p.FechaEntrega),
            ["Prestamo.FechaPrimeraCuota"] = F(cuotas.Count > 0 ? cuotas[0].FechaVencimiento : p.FechaPrimeraCuota),
            ["Prestamo.FechaUltimaCuota"] = F(cuotas.Count > 0 ? cuotas[^1].FechaVencimiento : p.FechaPrimeraCuota),
            ["Prestamista.Nombre"] = config.PrestamistaNombre ?? "—",
            ["Prestamista.DNI"] = config.PrestamistaDni ?? "—",
            ["Fecha.Hoy"] = F(hoy),
        };
        var filas = cuotas.Select(x => new FilaCronograma(
            x.Numero, F(x.FechaVencimiento), Dinero.Formatear(x.Monto), Dinero.Formatear(x.MontoCapital),
            Dinero.Formatear(x.MontoInteres))).ToList();
        return (valores, filas);
    }
}

internal sealed class ObtenerPlantillaContratoHandler(IConfiguracionRepositorio repo)
    : IRequestHandler<ObtenerPlantillaContratoQuery, PlantillaContratoDto>
{
    public async Task<PlantillaContratoDto> Handle(ObtenerPlantillaContratoQuery request, CancellationToken ct) =>
        (await repo.PlantillaContratoActivaAsync(ct)).ADto();
}

internal sealed class GuardarPlantillaContratoHandler(IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<GuardarPlantillaContratoCommand, PlantillaContratoDto>
{
    public async Task<PlantillaContratoDto> Handle(GuardarPlantillaContratoCommand request, CancellationToken ct) =>
        await NuevaVersion.Crear(repo, auditoria, uow, request.Contenido, ct);
}

internal sealed class RestaurarPlantillaContratoHandler(IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow)
    : IRequestHandler<RestaurarPlantillaContratoCommand, PlantillaContratoDto>
{
    public async Task<PlantillaContratoDto> Handle(RestaurarPlantillaContratoCommand request, CancellationToken ct) =>
        await NuevaVersion.Crear(repo, auditoria, uow, PlantillaContrato.Predeterminada, ct);
}

internal static class NuevaVersion
{
    public static async Task<PlantillaContratoDto> Crear(
        IConfiguracionRepositorio repo, IAuditoria auditoria, IUnidadDeTrabajo uow, string contenido, CancellationToken ct)
    {
        var versiones = await repo.VersionesContratoAsync(ct);
        foreach (var v in versiones.Where(x => x.Activa))
        {
            v.Desactivar();
        }

        var nueva = new PlantillaContrato(versiones.Select(v => v.Version).DefaultIfEmpty(0).Max() + 1, contenido);
        repo.AgregarPlantillaContrato(nueva);
        auditoria.Registrar("PlantillaContratoActualizada", "PlantillaContrato", nueva.Id, new { nueva.Version });
        await uow.GuardarCambiosAsync(ct);
        return nueva.ADto();
    }
}

internal sealed class ListarVersionesContratoHandler(IConfiguracionRepositorio repo)
    : IRequestHandler<ListarVersionesContratoQuery, IReadOnlyList<VersionPlantillaDto>>
{
    public async Task<IReadOnlyList<VersionPlantillaDto>> Handle(ListarVersionesContratoQuery request, CancellationToken ct) =>
        [.. (await repo.VersionesContratoAsync(ct)).OrderByDescending(v => v.Version)
            .Select(v => new VersionPlantillaDto(v.Version, v.CreadoEn, v.Activa))];
}

internal sealed class VistaPreviaPlantillaContratoHandler(IGeneradorPdf pdf, ContextoNegocio contexto)
    : IRequestHandler<VistaPreviaPlantillaContratoQuery, byte[]>
{
    public async Task<byte[]> Handle(VistaPreviaPlantillaContratoQuery request, CancellationToken ct)
    {
        // Datos de ejemplo, claramente ficticios.
        var cliente = new Cliente(new DatosCliente("Juan", "Ejemplo Prueba", "00000000", "900000000", "Av. Ejemplo 123", null, null));
        var prestamo = Prestamo.Crear("P-000000", cliente.Id, new CondicionesPrestamo(
            1000m, TipoInteres.Tasa, 0.15m, null, Modalidad.Semanal, null, null, 4, null,
            await contexto.HoyAsync(ct), null, 0.01m), null, contexto.Ahora);
        var config = await contexto.ConfiguracionAsync(ct);
        var (valores, filas) = ContratoMapeo.Armar(prestamo, cliente, config, await contexto.HoyAsync(ct));
        return pdf.GenerarContrato(request.Contenido, valores, filas);
    }
}

internal sealed class GenerarContratoHandler(
    OperacionesPrestamo ops,
    IConfiguracionRepositorio configuraciones,
    IGeneradorPdf pdf,
    IAlmacenamientoArchivos archivos,
    IControlPlan plan) : IRequestHandler<GenerarContratoCommand, ContratoDto>
{
    public async Task<ContratoDto> Handle(GenerarContratoCommand request, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(request.PrestamoId, ct);
        prestamo.ExigirNoAnulado();
        // Volver a generar el contrato de un préstamo no gasta otro.
        if (prestamo.Contrato?.PdfGeneradoRuta is null)
        {
            await plan.ExigirAsync(RecursoPlan.Contrato, ct);
        }

        var cliente = await ops.ClienteAsync(prestamo, ct);
        var plantilla = await configuraciones.PlantillaContratoActivaAsync(ct);
        var (valores, filas) = ContratoMapeo.Armar(prestamo, cliente, await ops.Contexto.ConfiguracionAsync(ct), await ops.Contexto.HoyAsync(ct));

        using var contenido = new MemoryStream(pdf.GenerarContrato(plantilla.Contenido, valores, filas));
        var ruta = await archivos.GuardarAsync(contenido, "pdf", "application/pdf", ct);
        var contrato = prestamo.RegistrarContratoGenerado(ruta, plantilla.Version, ops.Contexto.Ahora);
        await ops.GuardarSimpleAsync(ct);
        return contrato.ADto()!;
    }
}

internal sealed class AdjuntarContratoFirmadoHandler(OperacionesPrestamo ops, IAlmacenamientoArchivos archivos)
    : IRequestHandler<AdjuntarContratoFirmadoCommand, ContratoDto>
{
    public const int TamanoMaximo = 10 * 1024 * 1024;

    public async Task<ContratoDto> Handle(AdjuntarContratoFirmadoCommand request, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(request.PrestamoId, ct);
        if (request.Contenido.Length > TamanoMaximo)
        {
            throw new ApplicationError(TipoError.DemasiadoGrande, "archivo_muy_grande", "El archivo supera los 10 MB.");
        }

        var (extension, tipo) = TipoReal(request.Contenido)
            ?? throw new ApplicationError(TipoError.TipoNoPermitido, "tipo_no_permitido", "Solo se permiten PDF, JPG, PNG o WEBP.");

        using var contenido = new MemoryStream(request.Contenido);
        var ruta = await archivos.GuardarAsync(contenido, extension, tipo, ct);
        var contrato = prestamo.RegistrarContratoFirmado(ruta, tipo, ops.Contexto.Ahora);
        await ops.GuardarSimpleAsync(ct);
        return contrato.ADto()!;
    }

    /// <summary>Tipo según los primeros bytes (magic bytes), nunca según el nombre ni el Content-Type enviado.</summary>
    public static (string Extension, string ContentType)? TipoReal(ReadOnlySpan<byte> b)
    {
        if (b.StartsWith("%PDF-"u8))
        {
            return ("pdf", "application/pdf");
        }

        if (b.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
        {
            return ("jpg", "image/jpeg");
        }

        if (b.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return ("png", "image/png");
        }

        return b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b.Slice(8, 4).SequenceEqual("WEBP"u8)
            ? ("webp", "image/webp")
            : null;
    }
}

internal sealed class DescargarContratoHandler(OperacionesPrestamo ops, IAlmacenamientoArchivos archivos)
    : IRequestHandler<DescargarContratoQuery, ArchivoDescarga>
{
    public async Task<ArchivoDescarga> Handle(DescargarContratoQuery request, CancellationToken ct)
    {
        var prestamo = await ops.CargarAsync(request.PrestamoId, ct);
        var contrato = prestamo.Contrato ?? throw ApplicationError.NoEncontrado();
        var ruta = request.Firmado ? contrato.ArchivoFirmadoRuta : contrato.PdfGeneradoRuta;
        var tipo = request.Firmado ? contrato.ArchivoFirmadoTipo : "application/pdf";
        if (ruta is null || tipo is null)
        {
            throw ApplicationError.NoEncontrado();
        }

        var stream = await archivos.AbrirAsync(ruta, ct) ?? throw ApplicationError.NoEncontrado();
        var extension = Path.GetExtension(ruta);
        return new ArchivoDescarga(stream, tipo, $"{(request.Firmado ? "contrato-firmado" : "contrato")}-{prestamo.Codigo}{extension}");
    }
}
