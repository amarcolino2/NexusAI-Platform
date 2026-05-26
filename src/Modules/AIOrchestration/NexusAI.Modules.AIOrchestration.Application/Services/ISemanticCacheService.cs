namespace NexusAI.Modules.AIOrchestration.Application.Services;

public interface ISemanticCacheService
{
    Task<string?> GetAsync(string query, float[] queryEmbedding, CancellationToken cancellationToken = default);
    Task SetAsync(string query, float[] queryEmbedding, string response, CancellationToken cancellationToken = default);
}
