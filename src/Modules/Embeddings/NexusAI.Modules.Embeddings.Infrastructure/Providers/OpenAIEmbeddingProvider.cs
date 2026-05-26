using Microsoft.Extensions.Configuration;
using NexusAI.Modules.Embeddings.Application.Services;
using OpenAI.Embeddings;

namespace NexusAI.Modules.Embeddings.Infrastructure.Providers;

public sealed class OpenAIEmbeddingProvider : IEmbeddingProvider
{
    private readonly EmbeddingClient _client;
    private readonly string _model;

    public string ProviderName => "OpenAI";
    public int Dimensions => 1536;

    public OpenAIEmbeddingProvider(IConfiguration configuration)
    {
        var apiKey = configuration["OpenAI:ApiKey"]
            ?? throw new InvalidOperationException("OpenAI API key not configured.");
        _model = configuration["OpenAI:EmbeddingModel"] ?? "text-embedding-3-small";
        _client = new EmbeddingClient(_model, apiKey);
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        var response = await _client.GenerateEmbeddingAsync(text, cancellationToken: cancellationToken);
        return response.Value.ToFloats().ToArray();
    }

    public async Task<IReadOnlyList<float[]>> GenerateBatchEmbeddingsAsync(
        IEnumerable<string> texts,
        CancellationToken cancellationToken = default)
    {
        var textList = texts.ToList();
        var response = await _client.GenerateEmbeddingsAsync(textList, cancellationToken: cancellationToken);
        return response.Value.Select(e => e.ToFloats().ToArray()).ToList();
    }
}
