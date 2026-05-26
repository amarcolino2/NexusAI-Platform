using System.Diagnostics;
using System.Net.Mime;
using System.Text.Json;
using NexusAI.SharedKernel.Domain;

namespace NexusAI.API.Middleware;

public sealed class ExceptionHandlingMiddleware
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
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain exception: {Code}", ex.Code);
            RecordException(ex, isExpected: true);
            await WriteErrorAsync(context, StatusCodes.Status422UnprocessableEntity, ex.Code, ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning(ex, "Resource not found");
            RecordException(ex, isExpected: true);
            await WriteErrorAsync(context, StatusCodes.Status404NotFound, "NOT_FOUND", ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access");
            RecordException(ex, isExpected: true);
            await WriteErrorAsync(context, StatusCodes.Status403Forbidden, "FORBIDDEN", ex.Message);
        }
        catch (OperationCanceledException)
        {
            // Client disconnect — don't log as error, don't write response
            Activity.Current?.SetTag("nexusai.cancelled", true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception");
            RecordException(ex, isExpected: false);
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR",
                "An unexpected error occurred.");
        }
    }

    private static void RecordException(Exception ex, bool isExpected)
    {
        var activity = Activity.Current;
        if (activity is null) return;

        activity.RecordException(ex);
        if (!isExpected)
            activity.SetStatus(ActivityStatusCode.Error, ex.Message);
        activity.SetTag("exception.escaped", true);
        activity.SetTag("exception.expected", isExpected);
    }

    private static async Task WriteErrorAsync(
        HttpContext context, int statusCode, string code, string message)
    {
        if (context.Response.HasStarted) return;

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = MediaTypeNames.Application.Json;

        var correlationId = context.Items.TryGetValue(CorrelationIdMiddleware.ContextItemKey, out var cid)
            ? cid as string
            : null;

        var response = new
        {
            code,
            message,
            traceId = context.TraceIdentifier,
            correlationId
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(response,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
