namespace NexusAI.SharedKernel.Application;

/// <summary>
/// Provides the correlation ID for the current logical operation (HTTP request or background job).
/// Implementations should propagate the ID from incoming request headers or generate a new one.
/// </summary>
public interface ICorrelationIdProvider
{
    /// <summary>Gets the correlation ID for the current scope. Never null or empty.</summary>
    string CorrelationId { get; }
}
