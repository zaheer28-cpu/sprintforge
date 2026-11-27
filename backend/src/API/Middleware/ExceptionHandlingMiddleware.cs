using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SprintForge.Application.Common.Exceptions;

namespace SprintForge.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException ex)
        {
            await WriteProblemDetailsAsync(context, ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception processing {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteUnexpectedErrorAsync(context);
        }
    }

    private static async Task WriteProblemDetailsAsync(HttpContext context, AppException ex)
    {
        context.Response.StatusCode = ex.StatusCode;
        context.Response.ContentType = "application/problem+json";

        if (ex is ValidationAppException valEx)
        {
            var validationProblem = new ValidationProblemDetails(valEx.Errors)
            {
                Status = valEx.StatusCode,
                Title = valEx.Title,
                Detail = valEx.Message,
                Instance = context.Request.Path
            };
            validationProblem.Extensions["traceId"] = context.TraceIdentifier;
            await context.Response.WriteAsync(JsonSerializer.Serialize(validationProblem));
            return;
        }

        var problem = new ProblemDetails
        {
            Status = ex.StatusCode,
            Title = ex.Title,
            Detail = ex.Message,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }

    private static async Task WriteUnexpectedErrorAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Internal Server Error",
            Detail = "An unexpected error occurred while processing your request.",
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}
