using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Contracts.Commands;
using NexusAI.Modules.KnowledgeBase.Contracts.DTOs;
using NexusAI.Modules.KnowledgeBase.Domain.Aggregates;
using NexusAI.Modules.KnowledgeBase.Domain.Repositories;
using NexusAI.Modules.KnowledgeBase.Application.Services;

namespace NexusAI.Modules.KnowledgeBase.Application.Commands;

public sealed class UploadDocumentCommandHandler
    : IRequestHandler<UploadDocumentCommand, Result<DocumentDto>>
{
    private readonly IDocumentRepository _docRepo;
    private readonly IKnowledgeBaseRepository _kbRepo;
    private readonly IStorageService _storage;

    public UploadDocumentCommandHandler(
        IDocumentRepository docRepo,
        IKnowledgeBaseRepository kbRepo,
        IStorageService storage)
    {
        _docRepo = docRepo;
        _kbRepo = kbRepo;
        _storage = storage;
    }

    public async Task<Result<DocumentDto>> Handle(
        UploadDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var kb = await _kbRepo.GetByIdAsync(request.KnowledgeBaseId, cancellationToken);
        if (kb is null)
            return Result.Failure<DocumentDto>(new Error("KB_NOT_FOUND", "Knowledge base not found.", ErrorType.NotFound));

        var storagePath = await _storage.SaveAsync(
            request.FileName, request.ContentType, request.Content, cancellationToken);

        var fileSize = request.Content.CanSeek ? request.Content.Length : 0;
        var document = Document.Create(
            request.KnowledgeBaseId, request.FileName,
            request.ContentType, fileSize, storagePath);

        await _docRepo.AddAsync(document, cancellationToken);

        return Result.Success(new DocumentDto(
            document.Id, document.KnowledgeBaseId,
            document.FileName, document.ContentType,
            document.FileSizeBytes, document.Status.ToString(),
            document.StoragePath, document.ChunkCount,
            document.CreatedAt, document.ProcessedAt));
    }
}
