using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;

namespace NexusAI.Modules.AIOrchestration.Infrastructure.Resilience;

/// <summary>
/// Polly v8 resilience pipelines for the AIOrchestration module (LLM providers).
/// </summary>
public static class AIOrchestrationResiliencePipelines
{
    public const string LlmProvider = "NexusAI.AIOrchestration.LlmProvider";

    public static IServiceCollection AddAIOrchestrationResiliencePipelines(this IServiceCollection services)
    {
        services.AddResiliencePipeline(LlmProvider, builder =>
        {
            // Retry: 3 attempts, exponential backoff with jitter
            builder.AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(2),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .Handle<InvalidOperationException>(ex => ex.Message.Contains("429") || ex.Message.Contains("503"))
            });

            // Circuit breaker
            builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                SamplingDuration = TimeSpan.FromSeconds(60),
                MinimumThroughput = 3,
                BreakDuration = TimeSpan.FromSeconds(30)
            });
        });

        return services;
    }
}
