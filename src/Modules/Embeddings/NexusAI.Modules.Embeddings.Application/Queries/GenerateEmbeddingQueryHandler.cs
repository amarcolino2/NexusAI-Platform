using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Embeddings.Application.Services;
using NexusAI.Modules.Embeddings.Contracts.Queries;

namespace NexusAI.Modules.Embeddings.Application.Queries;

/// <summary>
/// Handles <see cref="GenerateEmbeddingQuery"/> — generates a single embedding vector.
/// Used by any module that needs embeddings without a direct assembly dependency on
/// <c>Embeddings.Application</c>.
/// </summary>
public sealed class GenerateEmbeddingQueryHandler
    : IRequestHandler<GenerateEmbeddingQuery, Result<float[]>>
{
    private readonly IEmbeddingProvider _provider;

    public GenerateEmbeddingQueryHandler(IEmbeddingProvider provider)
        => _provider = provider;

    public async Task<Result<float[]>> Handle(
        GenerateEmbeddingQuery request, CancellationToken cancellationToken)
    {
        var embedding = await _provider.GenerateEmbeddingAsync(request.Text, cancellationToken);
        return Result.Success(embedding);
    }
}
