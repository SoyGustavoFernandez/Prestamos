using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Dtos;
using Prestamos.Domain.Prestamos;

namespace Prestamos.Infrastructure.Persistence;

/// <summary>Lecturas por proyección directa (sin cargar agregados): tablero, listados y búsquedas.</summary>
internal sealed class Consultas(PrestamosDbContext db) : IConsultas
{
    private static readonly EstadoPrestamo[] Vigentes = [EstadoPrestamo.Activo, EstadoPrestamo.Prorrogado];
    private static readonly EstadoCuota[] Abiertas = [EstadoCuota.Pendiente, EstadoCuota.Parcial];

    public async Task<Paginado<ClienteResumenDto>> BuscarClientesAsync(
        string? texto, bool? activo, int page, int pageSize, DateOnly hoy, CancellationToken ct)
    {
        var q = db.Clientes.AsNoTracking();
        if (activo is { } a)
        {
            q = q.Where(c => c.Activo == a);
        }

        var t = texto?.Trim();
        if (!string.IsNullOrEmpty(t))
        {
            var digitos = new string([.. t.Where(char.IsAsciiDigit)]);
            var soloDigitos = digitos.Length == t.Replace(" ", string.Empty).Replace("-", string.Empty).Replace("+", string.Empty).Length;
            q = q.Where(c =>
                EF.Functions.Collate(c.Nombres + " " + c.Apellidos, "Latin1_General_CI_AI").Contains(t)
                || (soloDigitos && ((c.Dni != null && c.Dni.Contains(digitos)) || c.Telefono.Contains(digitos))));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderBy(c => c.Apellidos).ThenBy(c => c.Nombres).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new
            {
                c.Id, c.Nombres, c.Apellidos, c.Dni, c.Telefono, c.Activo,
                Vigentes = db.Prestamos.Count(p => p.ClienteId == c.Id && Vigentes.Contains(p.Estado)),
                Saldo = db.Prestamos.Where(p => p.ClienteId == c.Id && Vigentes.Contains(p.Estado))
                    .SelectMany(p => p.Cuotas).Where(x => Abiertas.Contains(x.Estado))
                    .Sum(x => x.Monto - x.PagadoCapital - x.PagadoInteres),
                Atrasado = db.Prestamos.Where(p => p.ClienteId == c.Id && Vigentes.Contains(p.Estado))
                    .SelectMany(p => p.Cuotas).Any(x => Abiertas.Contains(x.Estado) && x.FechaVencimiento < hoy),
            })
            .ToListAsync(ct);

        return new Paginado<ClienteResumenDto>(
            [.. items.Select(c => new ClienteResumenDto(
                c.Id, c.Nombres, c.Apellidos, $"{c.Nombres} {c.Apellidos}", c.Dni, c.Telefono, c.Activo, c.Vigentes, c.Saldo, c.Atrasado))],
            page, pageSize, total);
    }

    public async Task<IReadOnlyList<PrestamoResumenDto>> PrestamosDeClienteAsync(Guid clienteId, DateOnly hoy, CancellationToken ct)
    {
        var filas = await Proyectar(db.Prestamos.AsNoTracking().Where(p => p.ClienteId == clienteId), hoy).ToListAsync(ct);
        return [.. filas.Select(f => ADto(f, hoy))
            .OrderByDescending(p => p.Estado is EstadoPrestamo.Activo or EstadoPrestamo.Prorrogado)
            .ThenByDescending(p => p.FechaEntrega).ThenByDescending(p => p.Codigo)];
    }

    public Task<decimal> CapitalPendienteDeClienteAsync(Guid clienteId, CancellationToken ct) =>
        db.Prestamos.Where(p => p.ClienteId == clienteId && Vigentes.Contains(p.Estado))
            .SelectMany(p => p.Cuotas).Where(x => Abiertas.Contains(x.Estado))
            .SumAsync(x => x.MontoCapital - x.PagadoCapital, ct);

    public async Task<Paginado<PrestamoResumenDto>> ListarPrestamosAsync(FiltroPrestamos f, DateOnly hoy, CancellationToken ct)
    {
        var q = db.Prestamos.AsNoTracking().AsQueryable();
        if (f.Estados.Count > 0)
        {
            var estados = f.Estados.ToArray();
            q = q.Where(p => estados.Contains(p.Estado));
        }

        if (f.ClienteId is { } cliente)
        {
            q = q.Where(p => p.ClienteId == cliente);
        }

        if (f.Modalidad is { } modalidad)
        {
            q = q.Where(p => p.Modalidad == modalidad);
        }

        if (!string.IsNullOrWhiteSpace(f.Codigo))
        {
            var codigo = f.Codigo.Trim();
            q = q.Where(p => p.Codigo.Contains(codigo));
        }

        var proyectado = Proyectar(q, hoy);
        if (f.Atrasado is { } atrasado)
        {
            proyectado = atrasado ? proyectado.Where(x => x.Vencido > 0) : proyectado.Where(x => x.Vencido == 0);
        }

        var total = await proyectado.CountAsync(ct);
        var filas = await proyectado
            .OrderByDescending(x => x.FechaEntrega).ThenByDescending(x => x.Codigo)
            .Skip((f.Page - 1) * f.PageSize).Take(f.PageSize)
            .ToListAsync(ct);
        return new Paginado<PrestamoResumenDto>([.. filas.Select(x => ADto(x, hoy))], f.Page, f.PageSize, total);
    }

    public async Task<TableroDto> TableroAsync(DateOnly hoy, int diasProximos, CancellationToken ct)
    {
        var limite = hoy.AddDays(diasProximos);
        var filas = await (
            from x in db.Cuotas.AsNoTracking()
            join p in db.Prestamos on x.PrestamoId equals p.Id
            join c in db.Clientes on p.ClienteId equals c.Id
            where Vigentes.Contains(p.Estado) && Abiertas.Contains(x.Estado) && x.FechaVencimiento <= limite
            select new
            {
                CuotaId = x.Id, x.Numero, x.FechaVencimiento, x.Monto, x.Estado,
                Saldo = x.Monto - x.PagadoCapital - x.PagadoInteres,
                PrestamoId = p.Id, p.Codigo,
                TotalCuotas = p.Cuotas.Where(z => z.Estado != EstadoCuota.Anulada).Max(z => (int?)z.Numero) ?? p.NumeroCuotas,
                ClienteId = c.Id, c.Nombres, c.Apellidos,
            }).ToListAsync(ct);


        var items = filas.Select(f => new ItemCobroDto(
            f.PrestamoId, f.Codigo, f.CuotaId, f.Numero, f.TotalCuotas, f.ClienteId, $"{f.Nombres} {f.Apellidos}",
            f.FechaVencimiento, f.Monto, f.Saldo, Math.Max(0, hoy.DayNumber - f.FechaVencimiento.DayNumber), f.Estado)).ToList();

        var vencidos = items.Where(i => i.FechaVencimiento < hoy)
            .OrderByDescending(i => i.DiasAtraso).ThenBy(i => i.ClienteNombre, StringComparer.CurrentCultureIgnoreCase).ToList();
        var delDia = items.Where(i => i.FechaVencimiento == hoy)
            .OrderBy(i => i.ClienteNombre, StringComparer.CurrentCultureIgnoreCase).ToList();
        var proximos = items.Where(i => i.FechaVencimiento > hoy)
            .OrderBy(i => i.FechaVencimiento).ThenBy(i => i.ClienteNombre, StringComparer.CurrentCultureIgnoreCase).ToList();

        var cobrado = await db.Pagos.Where(p => !p.Anulado && p.FechaPago == hoy && p.Tipo != TipoPago.LiquidacionRenovacion)
            .SumAsync(p => p.Monto, ct);
        var capital = await (
            from x in db.Cuotas
            join p in db.Prestamos on x.PrestamoId equals p.Id
            where Vigentes.Contains(p.Estado) && Abiertas.Contains(x.Estado)
            select x.MontoCapital - x.PagadoCapital).SumAsync(ct);

        return new TableroDto(
            hoy,
            new TotalesDto(delDia.Sum(i => i.Saldo), vencidos.Sum(i => i.Saldo), cobrado, capital),
            vencidos, delDia, proximos);
    }

    public async Task<IReadOnlyList<PrestamoActivoDto>> PrestamosActivosAsync(DateOnly hoy, CancellationToken ct)
    {
        var filas = await Proyectar(db.Prestamos.AsNoTracking().Where(p => Vigentes.Contains(p.Estado)), hoy).ToListAsync(ct);
        return [.. filas
            .OrderBy(f => f.ProximoVencimiento is null).ThenBy(f => f.ProximoVencimiento).ThenBy(f => f.Codigo)
            .Select(f =>
            {
                var d = ADto(f, hoy);
                return new PrestamoActivoDto(d.Id, d.Codigo, d.ClienteId, d.ClienteNombre, d.ProximoVencimiento, d.SaldoPendiente,
                    d.MontoVencido, d.EstaAtrasado, d.DiasAtraso);
            })];
    }

    private IQueryable<FilaResumen> Proyectar(IQueryable<Prestamo> prestamos, DateOnly hoy) =>
        from p in prestamos
        join c in db.Clientes on p.ClienteId equals c.Id
        select new FilaResumen
        {
            Id = p.Id, Codigo = p.Codigo, ClienteId = c.Id, Nombres = c.Nombres, Apellidos = c.Apellidos,
            Capital = p.Capital, Total = p.Total, Modalidad = p.Modalidad, Estado = p.Estado, FechaEntrega = p.FechaEntrega,
            NumeroCuotas = p.NumeroCuotas,
            Saldo = p.Cuotas.Where(x => Abiertas.Contains(x.Estado)).Sum(x => x.Monto - x.PagadoCapital - x.PagadoInteres),
            ProximoVencimiento = p.Cuotas.Where(x => Abiertas.Contains(x.Estado)).Min(x => (DateOnly?)x.FechaVencimiento),
            Pagadas = p.Cuotas.Count(x => x.Estado == EstadoCuota.Pagada),
            MaxNumero = p.Cuotas.Where(x => x.Estado != EstadoCuota.Anulada).Max(x => (int?)x.Numero),
            Vencido = p.Cuotas.Where(x => Abiertas.Contains(x.Estado) && x.FechaVencimiento < hoy)
                .Sum(x => x.Monto - x.PagadoCapital - x.PagadoInteres),
            PrimerVencida = p.Cuotas.Where(x => Abiertas.Contains(x.Estado) && x.FechaVencimiento < hoy)
                .Min(x => (DateOnly?)x.FechaVencimiento),
        };

    private static PrestamoResumenDto ADto(FilaResumen f, DateOnly hoy)
    {
        return new PrestamoResumenDto(
            f.Id, f.Codigo, f.ClienteId, $"{f.Nombres} {f.Apellidos}", f.Capital, f.Total, f.Saldo, f.Modalidad, f.Estado,
            f.FechaEntrega, f.ProximoVencimiento, f.Pagadas, f.MaxNumero ?? f.NumeroCuotas, f.Vencido > 0,
            f.PrimerVencida is { } d ? hoy.DayNumber - d.DayNumber : 0, f.Vencido);
    }


    private sealed class FilaResumen
    {
        public Guid Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public Guid ClienteId { get; set; }
        public string Nombres { get; set; } = string.Empty;
        public string Apellidos { get; set; } = string.Empty;
        public decimal Capital { get; set; }
        public decimal Total { get; set; }
        public Modalidad Modalidad { get; set; }
        public EstadoPrestamo Estado { get; set; }
        public DateOnly FechaEntrega { get; set; }
        public int NumeroCuotas { get; set; }
        public decimal Saldo { get; set; }
        public DateOnly? ProximoVencimiento { get; set; }
        public int Pagadas { get; set; }
        public int? MaxNumero { get; set; }
        public decimal Vencido { get; set; }
        public DateOnly? PrimerVencida { get; set; }
    }
}
