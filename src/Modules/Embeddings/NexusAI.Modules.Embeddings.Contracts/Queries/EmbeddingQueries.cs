using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Embeddings.Contracts.DTOs;

namespace NexusAI.Modules.Embeddings.Contracts.Queries;

/// <summary>Generates a single embedding vector for the given text (used by cross-module callers via mediator).</summary>
public sealed record GenerateEmbeddingQuery(
    string Text) : IRequest<Result<float[]>>;

/// <summary>Runs Atlas Vector Search and returns the top-K most similar chunks.</summary>
public sealed record SearchSimilarChunksQuery(
    Guid KnowledgeBaseId,
    float[] QueryEmbedding,
    int TopK = 5,
    double MinScore = 0.7) : IRequest<Result<IReadOnlyList<SimilarChunkDto>>>;
