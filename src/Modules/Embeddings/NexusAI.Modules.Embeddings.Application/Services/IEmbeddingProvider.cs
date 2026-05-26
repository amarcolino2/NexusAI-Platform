namespace NexusAI.Modules.Embeddings.Application.Services;

public interface IEmbeddingProvider
{
    string ProviderName { get; }
    int Dimensions { get; }
    Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<float[]>> GenerateBatchEmbeddingsAsync(IEnumerable<string> texts, CancellationToken cancellationToken = default);
}
