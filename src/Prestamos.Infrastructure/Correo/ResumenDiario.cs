using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Common;
using Prestamos.Application.Cuenta;
using Prestamos.Domain.Tenants;
using Prestamos.Infrastructure.Identity;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Infrastructure.Correo;

internal sealed class ServicioResumen(PrestamosDbContext db, ITenantActual tenantActual, IEnviadorCorreo correo, TimeProvider reloj)
    : IServicioResumen
{
    public async Task<ResumenCorreoDto> EstadoAsync(CancellationToken ct)
    {
        var tenant = await TenantAsync(ct);
        return new ResumenCorreoDto(tenant.ResumenPorCorreo, correo.Configurado, await DiasRestantesAsync(db, tenant, reloj, ct));
    }

    public async Task CambiarAsync(bool activo, CancellationToken ct)
    {
        var tenant = await TenantAsync(ct);
        if (activo && await DiasRestantesAsync(db, tenant, reloj, ct) == 0)
        {
            throw ApplicationError.Conflicto("plan_limite",
                "Terminó su prueba del resumen diario. Para seguir, pase a un plan de pago.");
        }

        tenant.CambiarResumen(activo, DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime));
        await db.SaveChangesAsync(ct);
    }

    internal static async Task<int?> DiasRestantesAsync(PrestamosDbContext db, Tenant tenant, TimeProvider reloj, CancellationToken ct)
    {
        var hoy = DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);
        var tope = (await db.LimitesPlan.AsNoTracking().SingleOrDefaultAsync(ct))?.DiasResumen ?? LimitesPlan.SinLimite;
        if (tenant.PlanVigente(hoy) == TipoPlan.Pago || tope >= LimitesPlan.SinLimite)
        {
            return null;
        }

        var usados = tenant.ResumenDesde is { } desde ? hoy.DayNumber - desde.DayNumber : 0;
        return Math.Max(0, tope - usados);
    }

    private async Task<Tenant> TenantAsync(CancellationToken ct)
    {
        var id = tenantActual.TenantId ?? throw new InvalidOperationException("No hay tenant en el contexto.");
        return await db.Tenants.SingleAsync(x => x.Id == id, ct);
    }
}

/// <summary>
/// Envía una vez al día, desde las 7:00 de la zona horaria de cada negocio. Si la aplicación estaba apagada a esa
/// hora, lo envía al despertar.
/// </summary>
internal sealed partial class EnvioResumenDiario(
    IServiceScopeFactory ambitos, IEnviadorCorreo correo, IConfiguration configuration, TimeProvider reloj,
    ILogger<EnvioResumenDiario> logger) : BackgroundService
{
    private const int Hora = 7;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(TimeSpan.FromMinutes(10), reloj);
        while (await temporizador.WaitForNextTickAsync(stoppingToken))
        {
            await EnviarPendientesAsync(stoppingToken);
            await AvisarVencimientosAsync(stoppingToken);
        }
    }

    internal async Task EnviarPendientesAsync(CancellationToken ct)
    {
        if (!correo.Configurado)
        {
            return;
        }

        List<Guid> negocios;
        using (var ambito = ambitos.CreateScope())
        {
            negocios = await ambito.ServiceProvider.GetRequiredService<PrestamosDbContext>().Tenants
                .Where(x => x.ResumenPorCorreo && x.Estado == EstadoTenant.Activo).Select(x => x.Id).ToListAsync(ct);
        }

        foreach (var id in negocios)
        {
            try
            {
                await EnviarAsync(id, ct);
            }
#pragma warning disable CA1031 // El fallo de un negocio no debe dejar sin resumen a los demás.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Fallo(logger, ex.GetType().Name);
            }
        }
    }

    /// <summary>Tres días antes de que venza un plan de pago, una sola vez.</summary>
    internal async Task AvisarVencimientosAsync(CancellationToken ct)
    {
        if (!correo.Configurado)
        {
            return;
        }

        using var ambito = ambitos.CreateScope();
        var db = ambito.ServiceProvider.GetRequiredService<PrestamosDbContext>();
        var hoy = DateOnly.FromDateTime(reloj.GetUtcNow().AddHours(-5).UtcDateTime);
        var limite = hoy.AddDays(3);
        var porVencer = await db.Tenants
            .Where(x => x.Plan == TipoPlan.Pago && x.PlanHasta >= hoy && x.PlanHasta <= limite
                && (x.AvisoVencimiento == null || x.AvisoVencimiento != x.PlanHasta))
            .ToListAsync(ct);
        foreach (var tenant in porVencer)
        {
            var propietario = await db.Users.AsNoTracking()
                .Where(x => x.TenantId == tenant.Id && x.Rol == RolUsuario.Administrador)
                .Select(x => new { x.Email, x.Nombre }).FirstOrDefaultAsync(ct);
            tenant.MarcarAvisoVencimiento();
            await db.SaveChangesAsync(ct);
            if (propietario?.Email is not { } email
                || CorreosPlan.Crear(configuration, email, propietario.Nombre, "Su plan está por vencer",
                    $"El plan de pago de {tenant.Nombre} vence el {tenant.PlanHasta:dd/MM/yyyy}.",
                    "Renuévelo para no volver a los límites del plan gratuito.") is not { } mensaje)
            {
                continue;
            }

            try
            {
                await correo.EnviarAsync(mensaje, ct);
            }
#pragma warning disable CA1031 // El fallo de un envío no debe dejar sin aviso a los demás.
            catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Fallo(logger, ex.GetType().Name);
            }
        }
    }

    private async Task EnviarAsync(Guid tenantId, CancellationToken ct)
    {
        using var ambito = ambitos.CreateScope();
        var sp = ambito.ServiceProvider;
        // El identificador sale de la base, no de una petición.
        sp.GetRequiredService<ITenantActual>().Establecer(tenantId, null);
        var db = sp.GetRequiredService<PrestamosDbContext>();
        var tenant = await db.Tenants.SingleAsync(x => x.Id == tenantId, ct);

        var config = await db.Configuraciones.SingleAsync(ct);
        var local = TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById(config.ZonaHoraria));
        var hoy = DateOnly.FromDateTime(local.DateTime);
        if (local.Hour < Hora || tenant.UltimoResumen >= hoy
            || await ServicioResumen.DiasRestantesAsync(db, tenant, reloj, ct) == 0)
        {
            return;
        }

        var destinatario = await db.Users.AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Rol == RolUsuario.Administrador && x.EmailConfirmed)
            .Select(x => x.Email).FirstOrDefaultAsync(ct);
        var tablero = await sp.GetRequiredService<IConsultas>().TableroAsync(hoy, 0, ct);
        tenant.MarcarResumen(hoy);
        await db.SaveChangesAsync(ct);
        if (destinatario is null || tablero.Vencidos.Count + tablero.Hoy.Count == 0)
        {
            return;
        }

        var cultura = CultureInfo.GetCultureInfo("en-US");
        var texto = new StringBuilder($"Cobros del {hoy:dd/MM/yyyy}\n\n");
        var lista = PlantillaCorreo.Parrafo("Buenos días. Estos son sus cobros:");
        foreach (var (titulo, filas) in new[] { ("Vencidas", tablero.Vencidos), ("Para hoy", tablero.Hoy) })
        {
            if (filas.Count > 0)
            {
                lista += PlantillaCorreo.Lista($"{titulo} ({filas.Count})", filas.Take(50).Select(i =>
                    (i.ClienteNombre, $"Cuota {i.NumeroCuota} de {i.TotalCuotas}", string.Create(cultura, $"S/ {i.Saldo:N2}"))));
            }

            texto.Append(cultura, $"{titulo} ({filas.Count})\n");
            foreach (var i in filas.Take(50))
            {
                texto.Append(cultura, $"- {i.ClienteNombre}: S/ {i.Saldo:N2} (cuota {i.NumeroCuota}/{i.TotalCuotas})\n");
            }

            texto.Append('\n');
        }

        var url = DireccionPublica.Leer(configuration);
        var html = url is null
            ? $"<pre>{System.Net.WebUtility.HtmlEncode(texto.ToString())}</pre>"
            : PlantillaCorreo.Marco("Sus cobros de hoy", lista, "Abrir el tablero", url, "Puede desactivar este correo en Configuración.", "Resumen diario de Kompila Préstamos.");
        await correo.EnviarAsync(new CorreoSaliente(destinatario, $"Cobros del {hoy:dd/MM/yyyy}", texto.ToString(), html), ct);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "No se pudo enviar un resumen diario ({Error}).")]
    private static partial void Fallo(ILogger logger, string error);
}
