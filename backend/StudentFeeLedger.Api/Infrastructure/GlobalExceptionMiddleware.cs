using System.Text.Json;
using Npgsql;
using StudentFeeLedger.Api.Domain;

namespace StudentFeeLedger.Api.Infrastructure;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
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
        catch (DomainException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, ex.ErrorCode, ex.Message);
        }
        catch (PostgresException pgEx) when (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            _logger.LogWarning(pgEx, "PostgreSQL unique constraint violation: {Constraint}", pgEx.ConstraintName);
            await WriteErrorAsync(
                context,
                StatusCodes.Status409Conflict,
                "DUPLICATE_RESOURCE",
                "A conflicting record already exists for this operation.");
        }
        catch (PostgresException pgEx) when (pgEx.SqlState == PostgresErrorCodes.CheckViolation)
        {
            _logger.LogWarning(pgEx, "PostgreSQL check constraint violation: {Constraint}", pgEx.ConstraintName);
            await WriteErrorAsync(
                context,
                StatusCodes.Status422UnprocessableEntity,
                "CONSTRAINT_VIOLATION",
                "The request violates a financial or data integrity constraint.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "INTERNAL_SERVER_ERROR",
                "An unexpected server error occurred. Please try again.");
        }
    }

    private static async Task WriteErrorAsync(HttpContext context, int statusCode, string code, string message)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        var payload = JsonSerializer.Serialize(new
        {
            error = code,
            message,
            status = statusCode,
            traceId = context.TraceIdentifier
        });
        await context.Response.WriteAsync(payload);
    }
}
