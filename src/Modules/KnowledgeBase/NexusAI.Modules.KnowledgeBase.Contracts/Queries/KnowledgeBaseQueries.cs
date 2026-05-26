using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;

namespace NexusAI.Modules.KnowledgeBase.Contracts.Queries;

public sealed record GetKnowledgeBasesQuery(
    string WorkspaceId) : IRequest<Result<IReadOnlyList<KnowledgeBaseDto>>>;

public sealed record GetKnowledgeBaseByIdQuery(
    Guid Id) : IRequest<Result<KnowledgeBaseDto>>;

public sealed record GetDocumentsQuery(
    Guid KnowledgeBaseId) : IRequest<Result<IReadOnlyList<DocumentDto>>>;

public sealed record GetDocumentByIdQuery(
    Guid Id) : IRequest<Result<DocumentDto>>;

/// <summary>Returns up to <paramref name="Limit"/> documents in <c>Pending</c> status, for the ingestion worker.</summary>
public sealed record GetPendingDocumentsQuery(
    int Limit = 20) : IRequest<Result<IReadOnlyList<DocumentDto>>>;
