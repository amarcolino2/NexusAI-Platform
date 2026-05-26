using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;
using NexusAI.Modules.KnowledgeBase.Contracts.Queries;
using NexusAI.Modules.KnowledgeBase.Domain.Aggregates;
using NexusAI.Modules.KnowledgeBase.Domain.Repositories;

namespace NexusAI.Modules.KnowledgeBase.Application.Queries;

public sealed class GetKnowledgeBasesQueryHandler
    : IRequestHandler<GetKnowledgeBasesQuery, Result<IReadOnlyList<KnowledgeBaseDto>>>
{
    private readonly IKnowledgeBaseRepository _repo;

    public GetKnowledgeBasesQueryHandler(IKnowledgeBaseRepository repo) => _repo = repo;

    public async Task<Result<IReadOnlyList<KnowledgeBaseDto>>> Handle(
        GetKnowledgeBasesQuery request, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.WorkspaceId, out var workspaceId))
            return Result.Success<IReadOnlyList<KnowledgeBaseDto>>(Array.Empty<KnowledgeBaseDto>());

        var items = await _repo.GetByWorkspaceAsync(workspaceId, cancellationToken);
        var dtos = items.Select(kb => new KnowledgeBaseDto(
            kb.Id, kb.Name, kb.Description, kb.WorkspaceId.ToString(), 0, kb.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<KnowledgeBaseDto>>(dtos);
    }
}

public sealed class GetKnowledgeBaseByIdQueryHandler
    : IRequestHandler<GetKnowledgeBaseByIdQuery, Result<KnowledgeBaseDto>>
{
    private readonly IKnowledgeBaseRepository _repo;

    public GetKnowledgeBaseByIdQueryHandler(IKnowledgeBaseRepository repo) => _repo = repo;

    public async Task<Result<KnowledgeBaseDto>> Handle(
        GetKnowledgeBaseByIdQuery request, CancellationToken cancellationToken)
    {
        var kb = await _repo.GetByIdAsync(request.Id, cancellationToken);
        if (kb is null)
            return Result.Failure<KnowledgeBaseDto>(new Error("KB_NOT_FOUND", "Knowledge base not found.", ErrorType.NotFound));

        return Result.Success(new KnowledgeBaseDto(
            kb.Id, kb.Name, kb.Description, kb.WorkspaceId.ToString(), 0, kb.CreatedAt));
    }
}

public sealed class GetDocumentsQueryHandler
    : IRequestHandler<GetDocumentsQuery, Result<IReadOnlyList<DocumentDto>>>
{
    private readonly IDocumentRepository _repo;

    public GetDocumentsQueryHandler(IDocumentRepository repo) => _repo = repo;

    public async Task<Result<IReadOnlyList<DocumentDto>>> Handle(
        GetDocumentsQuery request, CancellationToken cancellationToken)
    {
        var docs = await _repo.GetByKnowledgeBaseAsync(request.KnowledgeBaseId, cancellationToken);
        var dtos = docs.Select(DocumentDtoMapper.MapToDto).ToList();
        return Result.Success<IReadOnlyList<DocumentDto>>(dtos);
    }
}

public sealed class GetDocumentByIdQueryHandler
    : IRequestHandler<GetDocumentByIdQuery, Result<DocumentDto>>
{
    private readonly IDocumentRepository _repo;

    public GetDocumentByIdQueryHandler(IDocumentRepository repo) => _repo = repo;

    public async Task<Result<DocumentDto>> Handle(
        GetDocumentByIdQuery request, CancellationToken cancellationToken)
    {
        var doc = await _repo.GetByIdAsync(request.Id, cancellationToken);
        if (doc is null)
            return Result.Failure<DocumentDto>(new Error("DOCUMENT_NOT_FOUND", "Document not found.", ErrorType.NotFound));

        return Result.Success(DocumentDtoMapper.MapToDto(doc));
    }
}

internal static class DocumentDtoMapper
{
    internal static DocumentDto MapToDto(Document d) => new(
        d.Id, d.KnowledgeBaseId, d.FileName, d.ContentType,
        d.FileSizeBytes, d.Status.ToString(), d.StoragePath,
        d.ChunkCount, d.CreatedAt, d.ProcessedAt);
}

public sealed class GetPendingDocumentsQueryHandler
    : IRequestHandler<GetPendingDocumentsQuery, Result<IReadOnlyList<DocumentDto>>>
{
    private readonly IDocumentRepository _repo;
    public GetPendingDocumentsQueryHandler(IDocumentRepository repo) => _repo = repo;

    public async Task<Result<IReadOnlyList<DocumentDto>>> Handle(
        GetPendingDocumentsQuery request, CancellationToken cancellationToken)
    {
        var docs = await _repo.GetPendingAsync(request.Limit, cancellationToken);
        return Result.Success<IReadOnlyList<DocumentDto>>(docs.Select(DocumentDtoMapper.MapToDto).ToList());
    }
}
