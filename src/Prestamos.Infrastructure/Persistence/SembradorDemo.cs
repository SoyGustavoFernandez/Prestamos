using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Domain.Clientes;
using Prestamos.Domain.Prestamos;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Identity;

namespace Prestamos.Infrastructure.Persistence;

/// <summary>
/// Datos de demostración (solo desarrollo, `Seed:Enabled`): 2 tenants ficticios con ~20 clientes y préstamos de todas
/// las modalidades, parciales, adelantos, atrasos, prórrogas y una renovación. Las fechas son relativas a "hoy".
///
/// CREDENCIALES SOLO DE DESARROLLO (ficticias y públicas; nunca usar fuera de esta máquina):
///   Tenant 1: <see cref="CorreoNorte"/>  /  <see cref="ClaveDemo"/>
///   Tenant 2: <see cref="CorreoSur"/>  /  <see cref="ClaveDemo"/>
/// </summary>
public sealed class SembradorDemo(IServiceScopeFactory scopes, TimeProvider reloj) : ISembradorDatos
{
    public const string CorreoNorte = "demo.norte@prestamos.test";
    public const string CorreoSur = "demo.sur@prestamos.test";
    public const string ClaveDemo = "Dev-Only-Demo-2026";

    private static readonly string[] Nombres =
    [
        "Ana", "Luis", "Rosa", "Carlos", "Elena", "Jorge", "Marta", "Pedro", "Lucía", "Raúl",
        "Sofía", "Diego", "Carmen", "Hugo", "Julia", "Mateo", "Paula", "Iván", "Nora", "Tomás",
    ];

    private static readonly string[] Apellidos =
    [
        "Ejemplo Uno", "Prueba Dos", "Demo Tres", "Muestra Cuatro", "Ficticio Cinco", "Simulado Seis", "Ejemplo Siete",
        "Prueba Ocho", "Demo Nueve", "Muestra Diez",
    ];

    private sealed record Definicion(string Negocio, string Correo, string Usuario, int Indice, decimal Factor, int Desfase);

    public async Task SembrarAsync(CancellationToken ct)
    {
        await SembrarTenantAsync(new Definicion("Créditos Demo Norte", CorreoNorte, "Admin Norte", 1, 1m, 0), ct);
        await SembrarTenantAsync(new Definicion("Préstamos Demo Sur", CorreoSur, "Admin Sur", 2, 1.5m, 1), ct);
    }

    private async Task SembrarTenantAsync(Definicion d, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<PrestamosDbContext>();
        var usuarios = sp.GetRequiredService<UserManager<Usuario>>();
        if (await usuarios.FindByEmailAsync(d.Correo) is not null)
        {
            return;
        }

        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var tenant = new Tenant(d.Negocio);
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(ct);

        var usuario = new Usuario { Id = Guid.CreateVersion7(), UserName = d.Correo, Email = d.Correo, Nombre = d.Usuario, TenantId = tenant.Id };
        var creado = await usuarios.CreateAsync(usuario, ClaveDemo);
        if (!creado.Succeeded)
        {
            throw new InvalidOperationException("No se pudo crear el usuario de demostración: " + string.Join(", ", creado.Errors.Select(e => e.Code)));
        }

        sp.GetRequiredService<ITenantActual>().Establecer(tenant.Id, usuario.Id);
        var iniciales = DatosIniciales.Crear();
        db.AddRange(iniciales);
        iniciales.OfType<ConfiguracionTenant>().Single().Actualizar(new DatosConfiguracion(
            [0.10m, 0.15m, 0.20m], 0.01m, "America/Lima", 1, 1, $"Prestamista Demo {d.Indice}", $"9{d.Indice}000000", "Av. Ficticia 100, Lima"));
        await db.SaveChangesAsync(ct);

        var hoy = reloj.HoyEn("America/Lima");
        var clientes = CrearClientes(d, db);
        await db.SaveChangesAsync(ct);

        var codigos = sp.GetRequiredService<IPrestamosRepositorio>();
        var escenarios = new Escenarios(db, codigos, reloj.GetUtcNow(), hoy.AddDays(-d.Desfase), d.Factor, ct);
        await escenarios.CrearAsync(clientes);
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    private static List<Cliente> CrearClientes(Definicion d, PrestamosDbContext db)
    {
        var lista = new List<Cliente>();
        for (var i = 0; i < 20; i++)
        {
            var cliente = new Cliente(new DatosCliente(
                Nombres[(i + d.Indice * 3) % Nombres.Length],
                Apellidos[i % Apellidos.Length],
                $"9{d.Indice}{i + 1:000000}",
                $"90{d.Indice}{i + 1:000000}",
                $"Calle Ficticia {100 + i}, Lima",
                i % 3 == 0 ? "Frente a la bodega (dato de ejemplo)" : null,
                null));
            if (i == 17)
            {
                cliente.Desactivar();
            }

            db.Clientes.Add(cliente);
            lista.Add(cliente);
        }

        return lista;
    }

    private sealed class Escenarios(
        PrestamosDbContext db, IPrestamosRepositorio codigos, DateTimeOffset ahora, DateOnly hoy, decimal factor, CancellationToken ct)
    {
        private static readonly MedioPago[] Medios = [MedioPago.Efectivo, MedioPago.Yape, MedioPago.Plin, MedioPago.Transferencia];
        private int _medio;

        public async Task CrearAsync(IReadOnlyList<Cliente> c)
        {
            decimal M(decimal x) => decimal.Round(x * factor, 0);

            // Diario con atraso de 4 días y un pago parcial.
            var p0 = await NuevoAsync(c[0], Cond(M(1000), Modalidad.Diario, 30, entrega: -10));
            Pagar(p0, 5);
            p0.RegistrarPago(20m, hoy, MedioPago.Yape, "Abono parcial", hoy, ahora);

            // Diario al día, con una cuota adelantada.
            var p1 = await NuevoAsync(c[1], Cond(M(500), Modalidad.Diario, 20, tasa: 0.20m, entrega: -6));
            Pagar(p1, 6);
            Pagar(p1, 1);

            // Semanal con 7 días de atraso y una cuota que vence hoy.
            var p2 = await NuevoAsync(c[2], Cond(M(2000), Modalidad.Semanal, 8, entrega: -21));
            Pagar(p2, 1);

            // Mensual a día fijo, con 1 cuota pagada.
            var p3 = await NuevoAsync(c[3], Cond(M(3000), Modalidad.Mensual, 6, tasa: 0.10m, entrega: -45, regla: ReglaMensual.DiaFijo, dia: 15));
            Pagar(p3, 1);

            // Mensual a fin de mes sin interés.
            var p4 = await NuevoAsync(c[4], Cond(M(5000), Modalidad.Mensual, 10, sin: true, entrega: -70, regla: ReglaMensual.FinDeMes));
            Pagar(p4, 2);

            // Pago único mensual que vence en 10 días.
            var vence = hoy.AddDays(10);
            await NuevoAsync(c[5], Cond(M(800), Modalidad.Mensual, 1, tasa: 0.20m, entrega: -20, regla: ReglaMensual.DiaFijo, dia: vence.Day, primera: 10));

            // Fecha libre que vence en 5 días, y otra que vence hoy.
            await NuevoAsync(c[6], Cond(M(1000), Modalidad.FechaLibre, 1, entrega: -25, primera: 5));
            await NuevoAsync(c[8], Cond(M(600), Modalidad.FechaLibre, 1, sin: true, entrega: -30, primera: 0));

            // Fecha libre con dos prórrogas (queda vencida).
            var p7 = await NuevoAsync(c[7], Cond(M(1000), Modalidad.FechaLibre, 1, entrega: -100, primera: -70));
            p7.Prorrogar(p7.CuotaMasAntigua!.FechaVencimiento, MedioPago.Efectivo, null, null, 1, hoy, ahora);
            p7.Prorrogar(p7.CuotaMasAntigua!.FechaVencimiento, MedioPago.Yape, null, null, 1, hoy, ahora);

            // Monto manual (caso 6 de la especificación) con pago parcial.
            var p9 = await NuevoAsync(c[9], new CondicionesPrestamo(
                5000m, TipoInteres.Manual, null, 6249.12m, Modalidad.Mensual, ReglaMensual.DiaFijo, 5, 12, 520.76m,
                hoy.AddDays(-35), null, 0.01m));
            p9.RegistrarPago(300m, hoy, MedioPago.Transferencia, null, hoy, ahora);

            // Cancelado.
            var p10 = await NuevoAsync(c[10], Cond(M(300), Modalidad.Diario, 10, tasa: 0.10m, entrega: -15));
            Pagar(p10, 10);

            // Renovación: el anterior queda Renovado y el nuevo descuenta el saldo.
            var p11 = await NuevoAsync(c[11], Cond(M(1000), Modalidad.Diario, 20, entrega: -12));
            Pagar(p11, 8);
            var nuevo = p11.Renovar(await codigos.SiguienteCodigoAsync(ct),
                Cond(M(1500), Modalidad.Semanal, 6, entrega: -2), "Renovación de demostración", ahora);
            db.Prestamos.Add(nuevo);

            // Anulado, y otro con un pago anulado.
            var p12 = await NuevoAsync(c[12], Cond(M(200), Modalidad.Diario, 10, entrega: 0));
            p12.Anular("Error de registro (dato de demostración)", ahora);
            var p13 = await NuevoAsync(c[13], Cond(M(400), Modalidad.Diario, 15, entrega: -3));
            Pagar(p13, 1);
            var errado = p13.RegistrarPago(40m, hoy, MedioPago.Efectivo, null, hoy, ahora);
            p13.AnularPago(errado.Id, "Se registró en el cliente equivocado", null, ahora);

            // Semanal sin interés con dos cuotas pagadas juntas (excedente adelanta).
            var p14 = await NuevoAsync(c[14], Cond(M(1200), Modalidad.Semanal, 4, sin: true, entrega: -7));
            p14.RegistrarPago(p14.Cuotas.OrderBy(x => x.Numero).First().Monto * 2, hoy, MedioPago.Efectivo, "Pagó dos cuotas juntas", hoy, ahora);

            // Entrega hoy: la primera cuota cae mañana.
            await NuevoAsync(c[15], Cond(M(600), Modalidad.Diario, 12, tasa: 0.20m, entrega: 0));

            // Casi terminado, con 5 cuotas vencidas.
            var p16 = await NuevoAsync(c[16], Cond(M(900), Modalidad.Diario, 25, entrega: -30));
            Pagar(p16, 20);
        }

        private CondicionesPrestamo Cond(
            decimal capital, Modalidad modalidad, int cuotas, decimal tasa = 0.15m, bool sin = false, int entrega = 0,
            ReglaMensual? regla = null, int? dia = null, int? primera = null) => new(
            capital, sin ? TipoInteres.SinInteres : TipoInteres.Tasa, sin ? null : tasa, null, modalidad, regla, dia, cuotas, null,
            hoy.AddDays(entrega), primera is null ? null : hoy.AddDays(primera.Value), 0.01m);

        private async Task<Prestamo> NuevoAsync(Cliente cliente, CondicionesPrestamo condiciones)
        {
            var prestamo = Prestamo.Crear(await codigos.SiguienteCodigoAsync(ct), cliente.Id, condiciones, null, ahora);
            db.Prestamos.Add(prestamo);
            return prestamo;
        }

        /// <summary>Paga n cuotas completas, cada una en su fecha de vencimiento (o hoy si aún no vence).</summary>
        private void Pagar(Prestamo prestamo, int cuotas)
        {
            for (var i = 0; i < cuotas && prestamo.CuotaMasAntigua is { } cuota; i++)
            {
                var fecha = cuota.FechaVencimiento < prestamo.FechaEntrega ? prestamo.FechaEntrega
                    : cuota.FechaVencimiento > hoy ? hoy : cuota.FechaVencimiento;
                prestamo.RegistrarPago(cuota.Saldo, fecha, Medios[_medio++ % Medios.Length], null, hoy, ahora);
            }
        }
    }
}
