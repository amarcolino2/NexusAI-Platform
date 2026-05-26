using System.Net.Http.Json;
using NexusAI.Modules.Embeddings.Application.Abstractions;

namespace NexusAI.Modules.Embeddings.Infrastructure.Providers;

/// <summary>
/// Embedding provider backed by a local Ollama instance
/// (e.g. nomic-embed-text or mxbai-embed-large).
/// </summary>
internal sealed class OllamaEmbeddingProvider : IEmbeddingProvider
{
    private readonly HttpClient _http;
    private readonly string _model;

    public OllamaEmbeddingProvider(HttpClient http, string model)
    {
        _http = http;
        _model = model;
    }

    public string ProviderName => "Ollama";

    // nomic-embed-text default 768; override per model if needed
    public int Dimensions => 768;

    public async Task<float[]> GenerateEmbeddingAsync(
        string text,
        CancellationToken cancellationToken = default)
    {
        var response = await CallOllamaAsync(text, cancellationToken);
        return response;
    }

    public async Task<IReadOnlyList<float[]>> GenerateBatchEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        var results = new List<float[]>(texts.Count);
        foreach (var text in texts)
            results.Add(await CallOllamaAsync(text, cancellationToken));
        return results;
    }

    private async Task<float[]> CallOllamaAsync(
        string text,
        CancellationToken cancellationToken)
    {
        var request = new { model = _model, prompt = text };
        var response = await _http.PostAsJsonAsync(
            "/api/embeddings", request, cancellationToken);

        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<OllamaEmbeddingResponse>(
            cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Null response from Ollama embeddings.");

        return body.Embedding;
    }

    private sealed record OllamaEmbeddingResponse(float[] Embedding);
}
