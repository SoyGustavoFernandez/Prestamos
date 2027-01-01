using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Cuenta;
using Prestamos.Domain.Prestamos;

namespace Prestamos.Infrastructure.Persistence;

/// <summary>Reportes del negocio en curso (todas las consultas pasan por el filtro global).</summary>
internal sealed class ServicioReportes(
    PrestamosDbContext db, IControlPlan plan, Application.Abstractions.IAuditoria auditoria) : IServicioReportes
{
    public async Task<IReadOnlyList<MesReporteDto>> MensualAsync(DateOnly hoy, CancellationToken ct)
    {
        var desde = new DateOnly(hoy.Year, hoy.Month, 1).AddMonths(-11);
        var prestado = await db.Prestamos.AsNoTracking()
            .Where(x => x.FechaEntrega >= desde && x.Estado != EstadoPrestamo.Anulado)
            .Select(x => new { x.FechaEntrega, x.Capital }).ToListAsync(ct);
        var pagos = await db.Pagos.AsNoTracking()
            .Where(x => !x.Anulado && x.FechaPago >= desde && x.Tipo != TipoPago.LiquidacionRenovacion)
            .Select(x => new { x.FechaPago, x.Monto, Interes = x.Aplicaciones.Sum(a => a.MontoInteres) }).ToListAsync(ct);

        return [.. Enumerable.Range(0, 12).Select(i => desde.AddMonths(11 - i)).Select(m => new MesReporteDto(
            m.Year, m.Month,
            prestado.Where(x => x.FechaEntrega.Year == m.Year && x.FechaEntrega.Month == m.Month).Sum(x => x.Capital),
            pagos.Where(x => x.FechaPago.Year == m.Year && x.FechaPago.Month == m.Month).Sum(x => x.Monto),
            pagos.Where(x => x.FechaPago.Year == m.Year && x.FechaPago.Month == m.Month).Sum(x => x.Interes)))];
    }

    public async Task<byte[]> ExcelAsync(DateOnly hoy, CancellationToken ct)
    {
        await plan.ExigirAsync(RecursoPlan.Exportacion, ct);
        using var libro = new XLWorkbook();

        var mensual = await MensualAsync(hoy, ct);
        Hoja(libro, "Resumen mensual", ["Mes", "Prestado", "Cobrado", "Interés cobrado"],
            mensual.Select(m => new XLCellValue[] { $"{m.Mes:00}/{m.Anio}", m.Prestado, m.Cobrado, m.InteresCobrado }));

        var clientes = await db.Clientes.AsNoTracking().ToListAsync(ct);
        var nombres = clientes.ToDictionary(x => x.Id, x => $"{x.Nombres} {x.Apellidos}");
        Hoja(libro, "Clientes", ["Nombres", "Apellidos", "DNI", "Celular", "Dirección"],
            clientes.Select(c => new XLCellValue[] { c.Nombres, c.Apellidos, c.Dni ?? string.Empty, c.Telefono, c.Direccion ?? string.Empty }));

        var prestamos = await db.Prestamos.AsNoTracking().OrderBy(x => x.FechaEntrega).ToListAsync(ct);
        var codigos = prestamos.ToDictionary(x => x.Id, x => x.Codigo);
        Hoja(libro, "Préstamos", ["Código", "Cliente", "Entrega", "Capital", "Modalidad", "Estado"],
            prestamos.Select(p => new XLCellValue[]
            {
                p.Codigo, nombres.GetValueOrDefault(p.ClienteId, string.Empty), p.FechaEntrega.ToDateTime(TimeOnly.MinValue),
                p.Capital, p.Modalidad.ToString(), p.Estado.ToString(),
            }));

        var pagos = await db.Pagos.AsNoTracking().OrderBy(x => x.FechaPago).ToListAsync(ct);
        Hoja(libro, "Pagos", ["Préstamo", "Fecha", "Monto", "Medio", "Anulado"],
            pagos.Select(p => new XLCellValue[]
            {
                codigos.GetValueOrDefault(p.PrestamoId, string.Empty), p.FechaPago.ToDateTime(TimeOnly.MinValue),
                p.Monto, p.Medio.ToString(), p.Anulado ? "Sí" : "No",
            }));

        auditoria.Registrar(ControlPlan.AccionExportar, "Reporte", Guid.CreateVersion7());
        await db.SaveChangesAsync(ct);

        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        return salida.ToArray();
    }

    private static void Hoja(XLWorkbook libro, string nombre, string[] titulos, IEnumerable<XLCellValue[]> filas)
    {
        var hoja = libro.Worksheets.Add(nombre);
        for (var c = 0; c < titulos.Length; c++)
        {
            hoja.Cell(1, c + 1).Value = titulos[c];
        }

        hoja.Row(1).Style.Font.Bold = true;
        var f = 2;
        foreach (var fila in filas)
        {
            for (var c = 0; c < fila.Length; c++)
            {
                // Se asigna como valor: un texto que empiece con "=" nunca se vuelve fórmula.
                hoja.Cell(f, c + 1).Value = fila[c];
            }

            f++;
        }

        // Ancho fijo: ajustar al contenido exige fuentes del sistema que el contenedor no tiene.
        hoja.Columns(1, titulos.Length).Width = 20;
    }
}
