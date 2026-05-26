using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;

namespace NexusAI.Modules.KnowledgeBase.Contracts.Commands;

public sealed record CreateKnowledgeBaseCommand(
    string Name,
    string Description,
    string WorkspaceId = "") : IRequest<Result<KnowledgeBaseDto>>;

public sealed record DeleteKnowledgeBaseCommand(
    Guid Id) : IRequest<Result>;

public sealed record UploadDocumentCommand(
    Guid KnowledgeBaseId,
    string FileName,
    string ContentType,
    Stream Content) : IRequest<Result<DocumentDto>>;

public sealed record DeleteDocumentCommand(
    Guid Id) : IRequest<Result>;

// ── Document lifecycle commands (called cross-module by the Embeddings pipeline) ──

public sealed record MarkDocumentProcessingCommand(
    Guid DocumentId) : IRequest<Result>;

public sealed record MarkDocumentProcessedCommand(
    Guid DocumentId,
    int ChunkCount) : IRequest<Result>;

public sealed record MarkDocumentFailedCommand(
    Guid DocumentId,
    string ErrorMessage) : IRequest<Result>;
