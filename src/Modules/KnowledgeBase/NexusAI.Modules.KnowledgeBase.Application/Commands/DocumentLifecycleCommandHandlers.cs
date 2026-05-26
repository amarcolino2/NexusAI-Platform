using MediatR;
using NexusAI.SharedKernel.Application;
using NexusAI.Modules.KnowledgeBase.Contracts.Commands;
using NexusAI.Modules.KnowledgeBase.Domain.Repositories;

namespace NexusAI.Modules.KnowledgeBase.Application.Commands;

/// <summary>Marks a document as Processing (ingestion has begun).</summary>
public sealed class MarkDocumentProcessingCommandHandler
    : IRequestHandler<MarkDocumentProcessingCommand, Result>
{
    private readonly IDocumentRepository _repo;
    public MarkDocumentProcessingCommandHandler(IDocumentRepository repo) => _repo = repo;

    public async Task<Result> Handle(MarkDocumentProcessingCommand request, CancellationToken cancellationToken)
    {
        var doc = await _repo.GetByIdAsync(request.DocumentId, cancellationToken);
        if (doc is null)
            return Result.Failure(new Error("DOCUMENT_NOT_FOUND", "Document not found.", ErrorType.NotFound));

        doc.MarkAsProcessing();
        await _repo.UpdateAsync(doc, cancellationToken);
        return Result.Success();
    }
}

/// <summary>Marks a document as Processed with the resulting chunk count.</summary>
public sealed class MarkDocumentProcessedCommandHandler
    : IRequestHandler<MarkDocumentProcessedCommand, Result>
{
    private readonly IDocumentRepository _repo;
    public MarkDocumentProcessedCommandHandler(IDocumentRepository repo) => _repo = repo;

    public async Task<Result> Handle(MarkDocumentProcessedCommand request, CancellationToken cancellationToken)
    {
        var doc = await _repo.GetByIdAsync(request.DocumentId, cancellationToken);
        if (doc is null)
            return Result.Failure(new Error("DOCUMENT_NOT_FOUND", "Document not found.", ErrorType.NotFound));

        doc.MarkAsProcessed(request.ChunkCount);
        await _repo.UpdateAsync(doc, cancellationToken);
        return Result.Success();
    }
}

/// <summary>Marks a document as Failed with the provided error message.</summary>
public sealed class MarkDocumentFailedCommandHandler
    : IRequestHandler<MarkDocumentFailedCommand, Result>
{
    private readonly IDocumentRepository _repo;
    public MarkDocumentFailedCommandHandler(IDocumentRepository repo) => _repo = repo;

    public async Task<Result> Handle(MarkDocumentFailedCommand request, CancellationToken cancellationToken)
    {
        var doc = await _repo.GetByIdAsync(request.DocumentId, cancellationToken);
        if (doc is null)
            return Result.Failure(new Error("DOCUMENT_NOT_FOUND", "Document not found.", ErrorType.NotFound));

        doc.MarkAsFailed(request.ErrorMessage);
        await _repo.UpdateAsync(doc, cancellationToken);
        return Result.Success();
    }
}
