namespace NexusAI.Modules.Embeddings.Domain.Entities;

public sealed class EmbeddingChunk
{
    public Guid Id { get; private set; }
    public Guid DocumentId { get; private set; }
    public Guid KnowledgeBaseId { get; private set; }
    public string Text { get; private set; } = string.Empty;
    public int ChunkIndex { get; private set; }
    public float[] Embedding { get; private set; } = Array.Empty<float>();
    public int TokenCount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    /// <summary>Vector similarity score — only populated by <c>SearchSimilarAsync</c>; zero for persisted chunks.</summary>
    public double Score { get; private set; }

    private EmbeddingChunk() { }

    public static EmbeddingChunk Create(
        Guid documentId,
        Guid knowledgeBaseId,
        string text,
        int chunkIndex,
        float[] embedding,
        int tokenCount = 0)
    {
        return new EmbeddingChunk
        {
            Id = Guid.NewGuid(),
            DocumentId = documentId,
            KnowledgeBaseId = knowledgeBaseId,
            Text = text,
            ChunkIndex = chunkIndex,
            Embedding = embedding,
            TokenCount = tokenCount,
            CreatedAt = DateTime.UtcNow
        };
    }
}
