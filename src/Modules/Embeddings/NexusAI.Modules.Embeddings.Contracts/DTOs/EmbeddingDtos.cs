namespace NexusAI.Modules.Embeddings.Contracts.DTOs;

public sealed record IngestResultDto(
    Guid DocumentId,
    int ChunksCreated,
    TimeSpan Duration);

public sealed record EmbeddingChunkDto(
    Guid Id,
    Guid DocumentId,
    Guid KnowledgeBaseId,
    string Text,
    int ChunkIndex,
    float[] Embedding);

public sealed record SimilarChunkDto(
    Guid ChunkId,
    Guid DocumentId,
    string Text,
    double Score);
