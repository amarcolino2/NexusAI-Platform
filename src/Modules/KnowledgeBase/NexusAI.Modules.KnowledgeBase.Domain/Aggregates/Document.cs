using NexusAI.SharedKernel.Domain;
using NexusAI.Modules.KnowledgeBase.Domain.Events;

namespace NexusAI.Modules.KnowledgeBase.Domain.Aggregates;

public enum DocumentStatus { Pending, Processing, Processed, Failed }

public sealed class Document : AggregateRoot
{
    public Guid KnowledgeBaseId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public string StoragePath { get; private set; } = string.Empty;
    public DocumentStatus Status { get; private set; } = DocumentStatus.Pending;
    public int ChunkCount { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }

    private Document() { }

    public static Document Create(
        Guid knowledgeBaseId,
        string fileName,
        string contentType,
        long fileSizeBytes,
        string storagePath)
    {
        var doc = new Document
        {
            Id = Guid.NewGuid(),
            KnowledgeBaseId = knowledgeBaseId,
            FileName = fileName,
            ContentType = contentType,
            FileSizeBytes = fileSizeBytes,
            StoragePath = storagePath,
            CreatedAt = DateTime.UtcNow
        };

        doc.RaiseDomainEvent(new DocumentUploadedEvent(doc.Id, knowledgeBaseId, fileName));
        return doc;
    }

    public void MarkAsProcessed(int chunkCount)
    {
        Status = DocumentStatus.Processed;
        ChunkCount = chunkCount;
        ProcessedAt = DateTime.UtcNow;
    }

    public void MarkAsFailed(string error)
    {
        Status = DocumentStatus.Failed;
        ErrorMessage = error;
    }

    public void MarkAsProcessing() => Status = DocumentStatus.Processing;
}
