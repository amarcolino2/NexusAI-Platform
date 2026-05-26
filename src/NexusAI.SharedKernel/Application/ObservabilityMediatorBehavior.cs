using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;
using NexusAI.SharedKernel.Observability;

namespace NexusAI.SharedKernel.Application;

/// <summary>
/// MediatR pipeline behavior that automatically creates an OTel span for every command and query.
/// Captures:
///   - Request type name and CQRS type (command / query)
///   - Success / failure status
///   - Exception recording on failure
///   - Wall-clock latency tag
/// Register with:
///   services.AddTransient(typeof(IPipelineBehavior&lt;,&gt;), typeof(ObservabilityMediatorBehavior&lt;,&gt;));
/// </summary>
public sealed class ObservabilityMediatorBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private static readonly ActivitySource _source = new("NexusAI.CQRS", "1.0.0");

    private readonly ILogger<ObservabilityMediatorBehavior<TRequest, TResponse>> _logger;

    public ObservabilityMediatorBehavior(
        ILogger<ObservabilityMediatorBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var cqrsType    = requestName.EndsWith("Command", StringComparison.OrdinalIgnoreCase)
                          ? "command"
                          : "query";

        var activityName = $"CQRS {requestName}";

        using var activity = _source.StartActivity(activityName, ActivityKind.Internal);
        activity?.SetTag("nexusai.cqrs.request",  requestName);
        activity?.SetTag("nexusai.cqrs.type",      cqrsType);
        activity?.SetTag("messaging.operation",    cqrsType);

        var sw = Stopwatch.StartNew();
        try
        {
            var response = await next();
            sw.Stop();

            activity?.SetTag("nexusai.cqrs.latency_ms", sw.Elapsed.TotalMilliseconds);
            activity?.SetTag("nexusai.success",          true);
            activity?.SetStatus(ActivityStatusCode.Ok);

            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            activity?.SetTag("nexusai.cancelled",        true);
            activity?.SetTag("nexusai.cqrs.latency_ms",  sw.Elapsed.TotalMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "CQRS handler failed: {Request}", requestName);

            activity?.RecordException(ex);
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            activity?.SetTag("nexusai.success",          false);
            activity?.SetTag("nexusai.cqrs.latency_ms",  sw.Elapsed.TotalMilliseconds);
            activity?.SetTag("exception.type",            ex.GetType().FullName);
            throw;
        }
    }
}
