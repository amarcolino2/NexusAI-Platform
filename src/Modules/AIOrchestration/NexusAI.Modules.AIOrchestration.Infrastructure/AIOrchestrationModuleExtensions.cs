using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.Modules.AIOrchestration.Application.Services;
using NexusAI.Modules.AIOrchestration.Infrastructure.Providers;
using NexusAI.Modules.AIOrchestration.Infrastructure.Resilience;
using NexusAI.Modules.AIOrchestration.Infrastructure.Services;
using StackExchange.Redis;

namespace NexusAI.Modules.AIOrchestration.Infrastructure;

public static class AIOrchestrationModuleExtensions
{
    public static IServiceCollection AddAIOrchestrationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisCs = configuration.GetConnectionString("Redis") ?? "localhost:6379";
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisCs));

        services.AddScoped<ILlmProvider, OpenAILlmProvider>();
        services.AddScoped<ISemanticCacheService, SemanticCacheService>();

        // Polly resilience pipelines (retry + circuit breaker for LLM provider calls)
        services.AddAIOrchestrationResiliencePipelines();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Commands.RagQueryCommandHandler).Assembly));

        return services;
    }
}
