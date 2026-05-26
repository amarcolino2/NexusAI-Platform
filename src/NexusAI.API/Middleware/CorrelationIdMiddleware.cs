using System.Diagnostics;
using NexusAI.SharedKernel.Application;

namespace NexusAI.API.Middleware;

/// <summary>
/// Extracts or generates a Correlation ID for every inbound request.
///
/// Priority order:
///   1. X-Correlation-Id header (from upstream gateway / client)
///   2. X-Request-Id header (nginx / load-balancer convention)
///   3. traceparent trace-id (W3C trace context)
///   4. Generated — 32-hex chars (new Guid, compact format)
///
/// The correlation ID is:
///  • Added to the response header X-Correlation-Id
///  • Injected into the current <see cref="Activity"/> as "nexusai.correlation_id"
///  • Pushed into Serilog's LogContext so every log line in this scope carries it
/// </summary>
public sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    public const string FallbackHeader = "X-Request-Id";
    public const string ContextItemKey = "CorrelationId";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);

        // Store in HttpContext for downstream access
        context.Items[ContextItemKey] = correlationId;

        // Propagate on the response so callers can correlate
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        // Enrich the active OTel span
        Activity.Current?.SetTag("nexusai.correlation_id", correlationId);

        // Push into Serilog's log context for every log line in this request scope
        using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
        using (Serilog.Context.LogContext.PushProperty("UserId",
            context.User?.FindFirst("sub")?.Value ?? "anonymous"))
        {
            await _next(context);
        }
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        // 1. Explicit correlation header
        if (context.Request.Headers.TryGetValue(HeaderName, out var header)
            && !string.IsNullOrWhiteSpace(header))
            return header.ToString();

        // 2. Nginx / ALB convention
        if (context.Request.Headers.TryGetValue(FallbackHeader, out var requestId)
            && !string.IsNullOrWhiteSpace(requestId))
            return requestId.ToString();

        // 3. Derive from W3C traceparent trace-id so all signals share the same ID
        if (Activity.Current?.TraceId is { } traceId && traceId != default)
            return traceId.ToString();

        // 4. Generate a new compact GUID
        return Guid.NewGuid().ToString("N");
    }
}

/// <summary>
/// <see cref="ICorrelationIdProvider"/> implementation backed by <see cref="IHttpContextAccessor"/>.
/// Scoped per HTTP request. Background services should use <see cref="AsyncLocalCorrelationIdProvider"/>.
/// </summary>
public sealed class HttpContextCorrelationIdProvider : ICorrelationIdProvider
{
    private readonly IHttpContextAccessor _accessor;

    public HttpContextCorrelationIdProvider(IHttpContextAccessor accessor)
        => _accessor = accessor;

    public string CorrelationId =>
        _accessor.HttpContext?.Items.TryGetValue(CorrelationIdMiddleware.ContextItemKey, out var id) == true
            && id is string s && !string.IsNullOrEmpty(s)
            ? s
            : Activity.Current?.TraceId.ToString() ?? "unknown";
}

/// <summary>
/// <see cref="ICorrelationIdProvider"/> backed by <see cref="AsyncLocal{T}"/>.
/// Suitable for background workers (<see cref="Microsoft.Extensions.Hosting.BackgroundService"/>)
/// where there is no HTTP context.
/// </summary>
public sealed class AsyncLocalCorrelationIdProvider : ICorrelationIdProvider
{
    private static readonly AsyncLocal<string?> _current = new();

    public string CorrelationId => _current.Value ??= Guid.NewGuid().ToString("N");

    public static void Set(string correlationId) => _current.Value = correlationId;
}
