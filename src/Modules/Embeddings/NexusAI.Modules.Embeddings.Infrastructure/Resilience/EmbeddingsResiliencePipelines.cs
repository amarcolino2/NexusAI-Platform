using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace NexusAI.Modules.Embeddings.Infrastructure.Resilience;

/// <summary>
/// Polly v8 resilience pipelines for the Embeddings module.
/// </summary>
public static class EmbeddingsResiliencePipelines
{
    public const string EmbeddingProvider = "NexusAI.Embeddings.EmbeddingProvider";

    public static IServiceCollection AddEmbeddingsResiliencePipelines(this IServiceCollection services)
    {
        services.AddResiliencePipeline(EmbeddingProvider, builder =>
        {
            // Retry: 3 attempts, exponential backoff starting at 1s, jitter applied
            builder.AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .Handle<InvalidOperationException>(ex => ex.Message.Contains("429") || ex.Message.Contains("503"))
            });

            // Circuit breaker: open after 50% failure rate over 30 s, stay open for 15 s
            builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                SamplingDuration = TimeSpan.FromSeconds(30),
                MinimumThroughput = 5,
                BreakDuration = TimeSpan.FromSeconds(15)
            });
        });

        return services;
    }
}
