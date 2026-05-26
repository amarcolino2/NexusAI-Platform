using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Embeddings.Contracts.DTOs;
using NexusAI.Modules.Embeddings.Contracts.Queries;
using NexusAI.Modules.Embeddings.Domain.Repositories;

namespace NexusAI.Modules.Embeddings.Application.Queries;

/// <summary>
/// Handles <see cref="SearchSimilarChunksQuery"/> — executes Atlas Vector Search
/// and returns the top-K semantically similar document chunks.
/// </summary>
public sealed class SearchSimilarChunksQueryHandler
    : IRequestHandler<SearchSimilarChunksQuery, Result<IReadOnlyList<SimilarChunkDto>>>
{
    private readonly IChunkRepository _chunkRepo;

    public SearchSimilarChunksQueryHandler(IChunkRepository chunkRepo)
        => _chunkRepo = chunkRepo;

    public async Task<Result<IReadOnlyList<SimilarChunkDto>>> Handle(
        SearchSimilarChunksQuery request, CancellationToken cancellationToken)
    {
        var chunks = await _chunkRepo.SearchSimilarAsync(
            request.KnowledgeBaseId,
            request.QueryEmbedding,
            request.TopK,
            request.MinScore,
            cancellationToken);

        var dtos = chunks
            .Select(c => new SimilarChunkDto(c.Id, c.DocumentId, c.Text, c.Score))
            .ToList();

        return Result.Success<IReadOnlyList<SimilarChunkDto>>(dtos);
    }
}
