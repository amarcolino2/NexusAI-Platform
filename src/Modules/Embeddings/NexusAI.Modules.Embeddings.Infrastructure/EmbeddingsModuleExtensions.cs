using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusAI.Modules.Embeddings.Application.Services;
using NexusAI.Modules.Embeddings.Domain.Repositories;
using NexusAI.Modules.Embeddings.Infrastructure.Chunking;
using NexusAI.Modules.Embeddings.Infrastructure.Extractors;
using NexusAI.Modules.Embeddings.Infrastructure.Providers;
using NexusAI.Modules.Embeddings.Infrastructure.Repositories;
using NexusAI.Modules.Embeddings.Infrastructure.Resilience;
using NexusAI.Modules.Embeddings.Infrastructure.Workers;

namespace NexusAI.Modules.Embeddings.Infrastructure;

public static class EmbeddingsModuleExtensions
{
    public static IServiceCollection AddEmbeddingsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<Persistence.EmbeddingsDbContext>();
        services.AddScoped<IChunkRepository, ChunkRepository>();
        services.AddScoped<IEmbeddingProvider, OpenAIEmbeddingProvider>();
        services.AddScoped<ITextChunker, RecursiveCharacterChunker>();

        // Text extractors — all registered as ITextExtractor; IEnumerable<ITextExtractor> resolves all
        services.AddScoped<ITextExtractor, PlainTextExtractor>();
        services.AddScoped<ITextExtractor, PdfTextExtractor>();

        // Polly resilience pipelines (retry + circuit breaker for embedding provider calls)
        services.AddEmbeddingsResiliencePipelines();

        // Background worker: polls for Pending documents and triggers the ingestion pipeline
        services.AddHostedService<DocumentIngestionWorker>();

        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssembly(
                typeof(Application.Commands.IngestDocumentCommandHandler).Assembly));

        return services;
    }
}
