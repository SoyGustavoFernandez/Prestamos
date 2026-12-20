using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Prestamos.Infrastructure.Persistence;

/// <summary>
/// Datos semilla de desarrollo. Registrar como scoped; debe ser idempotente y llamar a
/// ITenantActual.Establecer antes de guardar (un scope por tenant).
/// </summary>
public interface ISembradorDatos
{
    Task SembrarAsync(CancellationToken ct);
}

public static partial class DatabaseInitializer
{
    /// <summary>`Database:MigrateOnStartup` y `Seed:Enabled`: solo desarrollo; en producción migra el pipeline.</summary>
    public static async Task InicializarBaseDeDatosAsync(
        this IServiceProvider services,
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        if (!configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            return;
        }

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));
        for (var intento = 1; ; intento++)
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<PrestamosDbContext>().Database.MigrateAsync(ct);
                break;
            }
            catch (SqlException ex) when (intento < 15)
            {
                LogReintento(logger, intento, ex.Number);
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }

        if (configuration.GetValue<bool>("Seed:Enabled"))
        {
            await using var scope = services.CreateAsyncScope();
            foreach (var sembrador in scope.ServiceProvider.GetServices<ISembradorDatos>())
            {
                await sembrador.SembrarAsync(ct);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Base de datos no disponible (intento {Intento}, error SQL {Numero})")]
    private static partial void LogReintento(ILogger logger, int intento, int numero);
}
