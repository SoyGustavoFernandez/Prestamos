using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Auth;
using Prestamos.Application.Cuenta;
using Prestamos.Infrastructure.Correo;
using Prestamos.Infrastructure.Identity;
using Prestamos.Infrastructure.Pdf;
using Prestamos.Infrastructure.Persistence;
using Prestamos.Infrastructure.Storage;

namespace Prestamos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ITenantActual, TenantActual>();

        // La configuración se lee al resolver para que las pruebas puedan sobrescribirla.
        services.AddDbContext<PrestamosDbContext>((sp, options) => options.UseSqlServer(
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Prestamos")));
        services.AddScoped<IUnidadDeTrabajo>(sp => sp.GetRequiredService<PrestamosDbContext>());

        services.AddIdentityCore<Usuario>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<PrestamosDbContext>();
        services.AddScoped<IServicioAutenticacion, ServicioAutenticacion>();
        services.AddSingleton<IVerificadorGoogle, VerificadorGoogle>();
        services.AddSingleton<IEnviadorCorreo, EnviadorSmtp>();
        services.AddSingleton<ColaCorreo>();
        services.AddSingleton<IColaCorreo>(sp => sp.GetRequiredService<ColaCorreo>());
        services.AddHostedService(sp => sp.GetRequiredService<ColaCorreo>());
        services.AddSingleton<EnviosRecientes>();
        services.AddScoped<VerificacionCorreo>();
        services.AddScoped<CorreoBienvenida>();
        services.AddScoped<IServicioRecuperacion, ServicioRecuperacion>();
        services.AddScoped<IPrestamosRepositorio, PrestamosRepositorio>();
        services.AddScoped<IClientesRepositorio, ClientesRepositorio>();
        services.AddScoped<IConfiguracionRepositorio, ConfiguracionRepositorio>();
        services.AddScoped<IAuditoria, AuditoriaRepositorio>();
        services.AddScoped<IConsultas, Consultas>();
        services.AddScoped<IServicioCuenta, ServicioCuenta>();
        services.AddScoped<IControlPlan, ControlPlan>();
        services.AddScoped<IServicioDueno, ServicioDueno>();
        services.AddScoped<IServicioReportes, ServicioReportes>();
        services.AddScoped<IServicioResumen, ServicioResumen>();
        services.AddScoped<IServicioCobradores, ServicioCobradores>();
        services.AddSingleton<EnvioResumenDiario>();
        services.AddHostedService(sp => sp.GetRequiredService<EnvioResumenDiario>());
        services.AddScoped<ITenantInicializador, TenantInicializador>();
        services.AddScoped<TokensApiServicio>();
        services.AddSingleton<IGeneradorPdf, GeneradorPdf>();
        services.AddScoped<ISembradorDatos, SembradorDemo>();
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Seccion));

        var storage = configuration.GetSection(StorageOptions.Seccion).Get<StorageOptions>() ?? new StorageOptions();
        services.AddSingleton(storage);
        if (storage.Provider.Equals("AzureBlob", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton(_ => new BlobContainerClient(storage.ConnectionString, storage.Container));
            services.AddScoped<IAlmacenamientoArchivos, AlmacenamientoBlob>();
        }
        else
        {
            services.AddScoped<IAlmacenamientoArchivos, AlmacenamientoLocal>();
        }

        services.AddHealthChecks().AddDbContextCheck<PrestamosDbContext>("database", tags: ["ready"]);
        return services;
    }
}
