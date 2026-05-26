using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.Embeddings.Contracts.DTOs;

namespace NexusAI.Modules.Embeddings.Contracts.Commands;

public sealed record IngestDocumentCommand(
    Guid DocumentId,
    Guid KnowledgeBaseId) : IRequest<Result<IngestResultDto>>;

public sealed record DeleteDocumentEmbeddingsCommand(
    Guid DocumentId) : IRequest<Result>;
