using NexusAI.Modules.Embeddings.Domain.Entities;

namespace NexusAI.Modules.Embeddings.Domain.Repositories;

public interface IChunkRepository
{
    Task AddManyAsync(IEnumerable<EmbeddingChunk> chunks, CancellationToken cancellationToken = default);
    Task DeleteByDocumentAsync(Guid documentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EmbeddingChunk>> SearchSimilarAsync(
        Guid knowledgeBaseId,
        float[] queryVector,
        int topK,
        double minScore,
        CancellationToken cancellationToken = default);
}
