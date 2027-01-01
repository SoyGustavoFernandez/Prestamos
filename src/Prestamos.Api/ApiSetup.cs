using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Prestamos.Api.Endpoints;
using Prestamos.Api.Infrastructure;
using Prestamos.Application;
using Prestamos.Infrastructure;
using Prestamos.Infrastructure.Identity;
using Serilog;

namespace Prestamos.Api;

public static class ApiSetup
{
    public const string RateLimitAuth = "auth";
    public const string RateLimitResumen = "resumen";

    public static void AddApi(this WebApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddSerilog((sp, logger) => logger
            .ReadFrom.Configuration(sp.GetRequiredService<IConfiguration>())
            .Enrich.FromLogContext());

        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            // Solo la subida del contrato firmado admite más (RequestSizeLimit en su endpoint).
            k.Limits.MaxRequestBodySize = 1024 * 1024;
        });

        services.AddApplication();
        services.AddInfrastructure(builder.Configuration);

        services.ConfigureHttpJsonOptions(o =>
            {
                o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
                o.SerializerOptions.Converters.Add(new FechaHoraUtcConverter());
            });
        services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);

        services.AddApiProblemDetails();
        services.AddOpenApi("v1");

        AddAutenticacion(services);
        AddLimites(services);
    }

    public static void UseApi(this WebApplication app)
    {
        var configuration = app.Configuration;
        ConfiguracionSegura.Exigir(configuration, app.Environment);

        if (configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
        {
            var forwarded = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
                ForwardLimit = 1,
            };
            foreach (var red in configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
            {
                forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(red));
            }

            app.UseForwardedHeaders(forwarded);
            app.UseIpDeCloudflare();
        }

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        if (configuration.GetValue<bool>("Https:Redirect"))
        {
            app.UseHttpsRedirection();
        }

        var sirveWeb = AplicacionWeb.Incluida(app.Environment);
        if (sirveWeb)
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
        }

        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseMiddleware<TenantMiddleware>();
        app.UseAuthorization();
        app.UseMiddleware<PermisosCobradorMiddleware>();

        app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") })
            .AllowAnonymous();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
        }

        app.MapEndpointModules(app.MapGroup("/api/v1"));

        if (sirveWeb)
        {
            app.MapAplicacionWeb();
        }
    }

    private static void AddAutenticacion(IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .Validate(o => Encoding.UTF8.GetByteCount(o.Key) >= 32, "Jwt:Key debe tener al menos 32 bytes.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer()
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TokenApiHandler>(TokenApiAuthentication.Esquema, _ => { });
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((bearer, jwtOptions, reloj) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TimeProvider = reloj;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = Claims.UsuarioId,
                    RoleClaimType = Claims.Rol,
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(TokenApiAuthentication.Politica, p => p.AddAuthenticationSchemes(TokenApiAuthentication.Esquema).RequireAuthenticatedUser());
    }

    private static void AddLimites(IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return ValueTask.CompletedTask;
            };

            options.AddPolicy(RateLimitAuth, http => Ventana(http, "RateLimiting:AuthPorMinuto", 10));
            options.AddPolicy(RateLimitResumen, http => Ventana(http, "RateLimiting:ResumenPorMinuto", 30));
        });
    }

    private static RateLimitPartition<string> Ventana(HttpContext http, string clave, int porDefecto)
    {
        var limite = http.RequestServices.GetRequiredService<IConfiguration>().GetValue(clave, porDefecto);
        var ip = http.Connection.RemoteIpAddress ?? IPAddress.None;
        return RateLimitPartition.GetFixedWindowLimiter(ip.ToString(), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limite,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
        });
    }
}
