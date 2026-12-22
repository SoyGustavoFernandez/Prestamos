using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Prestamos.Application.Abstractions;
using Prestamos.Application.Common;
using Prestamos.Domain.Common;
using Prestamos.Infrastructure.Persistence;

namespace Prestamos.Api.Infrastructure;

internal static class Errores
{
    private const string BaseTipo = "https://prestamos.local/errores/";

    private static readonly Dictionary<int, (string Codigo, string Titulo)> PorEstado = new()
    {
        [400] = ("validacion", "Datos no válidos"),
        [401] = ("no_autenticado", "No autenticado"),
        [403] = ("prohibido", "Acceso denegado"),
        [404] = ("no_encontrado", "No encontrado"),
        [405] = ("metodo_no_permitido", "Método no permitido"),
        [409] = ("conflicto", "Conflicto"),
        [413] = ("archivo_muy_grande", "Contenido demasiado grande"),
        [415] = ("tipo_no_permitido", "Tipo de contenido no permitido"),
        [422] = ("regla_de_negocio", "Operación no permitida"),
        [429] = ("demasiadas_peticiones", "Demasiadas peticiones"),
        [500] = ("error_interno", "Error interno"),
    };

    public static void AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var (codigo, titulo) = PorEstado.GetValueOrDefault(problem.Status ?? 500, ("error", "Error"));
            problem.Extensions.TryAdd("code", codigo);
            problem.Type = BaseTipo + problem.Extensions["code"];
            problem.Title = titulo;
            problem.Instance = context.HttpContext.Request.Path;
            problem.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
        });
    }
}

internal sealed partial class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = Traducir(exception);
        if (problem.Status >= 500)
        {
            Registrar(exception);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
        });
    }

    private static ProblemDetails Traducir(Exception exception)
    {
        switch (exception)
        {
            case ValidationException v:
                var errores = v.Errors
                    .GroupBy(e => CamelCase(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
                var validacion = Crear(400, "validacion", "Revise los campos indicados.");
                validacion.Extensions["errors"] = errores;
                return validacion;

            case BadHttpRequestException b:
                return Crear(b.StatusCode, null, "La petición no tiene un formato válido.");

            case InvalidDataException:
                return Crear(400, "validacion", "La petición no tiene un formato válido.");

            case DomainException d:
                var regla = Crear(422, d.Codigo, d.Message);
                foreach (var (clave, valor) in d.Datos)
                {
                    regla.Extensions[clave] = valor;
                }

                return regla;

            case ApplicationError a:
                var estado = a.Tipo switch
                {
                    TipoError.NoAutenticado => 401,
                    TipoError.Prohibido => 403,
                    TipoError.NoEncontrado => 404,
                    TipoError.DemasiadoGrande => 413,
                    TipoError.TipoNoPermitido => 415,
                    _ => 409,
                };
                return Crear(estado, a.Codigo, a.Message);

            case ViolacionUnicaException:
                return Crear(409, "conflicto", "Ya existe un registro con esos datos.");

            case ConcurrenciaException:
            case DbUpdateConcurrencyException:
                return Crear(409, "concurrencia", "Los datos cambiaron mientras los editaba. Recargue e intente de nuevo.");

            case TenantNoAutorizadoException:
                return Crear(404, "no_encontrado", "No se encontró el recurso solicitado.");

            default:
                return Crear(500, null, "Ocurrió un error inesperado.");
        }
    }

    private static ProblemDetails Crear(int estado, string? codigo, string detalle)
    {
        var problem = new ProblemDetails { Status = estado, Detail = detalle };
        if (codigo is not null)
        {
            problem.Extensions["code"] = codigo;
        }

        return problem;
    }

    private static string CamelCase(string ruta) =>
        ruta.StartsWith("Datos.", StringComparison.Ordinal) ? CamelCase(ruta["Datos.".Length..]) :
        string.Join('.', ruta.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));

    private void Registrar(Exception exception)
    {
        // Los mensajes de SQL Server pueden citar valores duplicados (DNI): solo el número de error.
        if (exception.GetBaseException() is SqlException sql)
        {
            LogErrorSql(logger, sql.Number, exception.GetType().Name);
        }
        else
        {
            LogError(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Error no controlado")]
    private static partial void LogError(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error de base de datos {Numero} ({Tipo})")]
    private static partial void LogErrorSql(ILogger logger, int numero, string tipo);
}
