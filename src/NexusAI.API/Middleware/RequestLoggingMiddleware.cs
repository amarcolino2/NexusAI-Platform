using System.Diagnostics;

namespace NexusAI.API.Middleware;

/// <summary>
/// Enriches every request with structured log properties and OTel span tags:
/// TraceId, CorrelationId, UserId, HTTP method/path, status code, response time, body size.
/// Runs after <see cref="CorrelationIdMiddleware"/> so CorrelationId is already in HttpContext.
/// </summary>
public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        var traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
        var correlationId = context.Items.TryGetValue(CorrelationIdMiddleware.ContextItemKey, out var cid)
            ? cid as string ?? traceId
            : traceId;

        var userId = context.User?.FindFirst("sub")?.Value ?? "anonymous";
        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "/";
        var requestSize = context.Request.ContentLength ?? 0;

        // Enrich the active OTel span with HTTP + identity attributes
        var activity = Activity.Current;
        activity?.SetTag("http.request.content_length", requestSize);
        activity?.SetTag("enduser.id", userId);
        activity?.SetTag("nexusai.correlation_id", correlationId);

        try
        {
            await _next(context);
        }
        finally
        {
            sw.Stop();
            var statusCode = context.Response.StatusCode;
            var responseSize = context.Response.ContentLength ?? 0;
            var elapsed = sw.Elapsed.TotalMilliseconds;

            activity?.SetTag("http.response.content_length", responseSize);

            // Structured log: every field is individually queryable in Seq / Elasticsearch
            using (_logger.BeginScope(new Dictionary<string, object>
            {
                ["TraceId"]       = traceId,
                ["CorrelationId"] = correlationId,
                ["UserId"]        = userId,
                ["RequestPath"]   = path,
                ["RequestMethod"] = method,
                ["StatusCode"]    = statusCode,
                ["ElapsedMs"]     = elapsed,
                ["RequestBytes"]  = requestSize,
                ["ResponseBytes"] = responseSize
            }))
            {
                var level = statusCode >= 500 ? LogLevel.Error
                          : statusCode >= 400 ? LogLevel.Warning
                          : LogLevel.Debug; // Serilog request logging already handles Information

                if (level > LogLevel.Debug)
                {
                    _logger.Log(level,
                        "HTTP {RequestMethod} {RequestPath} → {StatusCode} in {ElapsedMs:F1}ms [corr:{CorrelationId}]",
                        method, path, statusCode, elapsed, correlationId);
                }
            }
        }
    }
}
