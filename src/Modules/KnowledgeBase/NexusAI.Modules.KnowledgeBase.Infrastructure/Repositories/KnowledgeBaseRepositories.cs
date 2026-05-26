using MongoDB.Driver;
using NexusAI.Modules.KnowledgeBase.Domain.Aggregates;
using NexusAI.Modules.KnowledgeBase.Domain.Repositories;
using NexusAI.Modules.KnowledgeBase.Infrastructure.Persistence;

namespace NexusAI.Modules.KnowledgeBase.Infrastructure.Repositories;

public sealed class KnowledgeBaseRepository : IKnowledgeBaseRepository
{
    private readonly IMongoCollection<KnowledgeBaseDocument> _col;

    public KnowledgeBaseRepository(KnowledgeBaseDbContext ctx) => _col = ctx.KnowledgeBases;

    public async Task<Domain.Aggregates.KnowledgeBase?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _col.Find(d => d.Id == id.ToString() && d.IsActive).FirstOrDefaultAsync(ct);
        return doc is null ? null : Map(doc);
    }

    public async Task<IReadOnlyList<Domain.Aggregates.KnowledgeBase>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct = default)
    {
        var docs = await _col.Find(d => d.WorkspaceId == workspaceId.ToString() && d.IsActive).ToListAsync(ct);
        return docs.Select(Map).ToList();
    }

    public async Task AddAsync(Domain.Aggregates.KnowledgeBase kb, CancellationToken ct = default)
        => await _col.InsertOneAsync(MapToDoc(kb), cancellationToken: ct);

    public async Task UpdateAsync(Domain.Aggregates.KnowledgeBase kb, CancellationToken ct = default)
        => await _col.ReplaceOneAsync(d => d.Id == kb.Id.ToString(), MapToDoc(kb), cancellationToken: ct);

    private static Domain.Aggregates.KnowledgeBase Map(KnowledgeBaseDocument d)
    {
        var kb = (Domain.Aggregates.KnowledgeBase)System.Runtime.CompilerServices.RuntimeHelpers
            .GetUninitializedObject(typeof(Domain.Aggregates.KnowledgeBase));
        typeof(NexusAI.SharedKernel.Domain.Entity).GetProperty("Id")!.SetValue(kb, Guid.Parse(d.Id));
        typeof(Domain.Aggregates.KnowledgeBase).GetProperty("Name")!.SetValue(kb, d.Name);
        typeof(Domain.Aggregates.KnowledgeBase).GetProperty("Description")!.SetValue(kb, d.Description);
        typeof(Domain.Aggregates.KnowledgeBase).GetProperty("WorkspaceId")!.SetValue(kb, Guid.Parse(d.WorkspaceId));
        typeof(Domain.Aggregates.KnowledgeBase).GetProperty("IsActive")!.SetValue(kb, d.IsActive);
        typeof(Domain.Aggregates.KnowledgeBase).GetProperty("CreatedAt")!.SetValue(kb, d.CreatedAt);
        return kb;
    }

    private static KnowledgeBaseDocument MapToDoc(Domain.Aggregates.KnowledgeBase kb) => new()
    {
        Id = kb.Id.ToString(),
        Name = kb.Name,
        Description = kb.Description,
        WorkspaceId = kb.WorkspaceId.ToString(),
        IsActive = kb.IsActive,
        CreatedAt = kb.CreatedAt,
        UpdatedAt = kb.UpdatedAt
    };
}

public sealed class DocumentRepository : IDocumentRepository
{
    private readonly IMongoCollection<DocumentRecord> _col;

    public DocumentRepository(KnowledgeBaseDbContext ctx) => _col = ctx.Documents;

    public async Task<Document?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var doc = await _col.Find(d => d.Id == id.ToString()).FirstOrDefaultAsync(ct);
        return doc is null ? null : Map(doc);
    }

    public async Task<IReadOnlyList<Document>> GetByKnowledgeBaseAsync(Guid kbId, CancellationToken ct = default)
    {
        var docs = await _col.Find(d => d.KnowledgeBaseId == kbId.ToString()).ToListAsync(ct);
        return docs.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<Document>> GetPendingAsync(int limit = 50, CancellationToken ct = default)
    {
        var docs = await _col
            .Find(d => d.Status == nameof(DocumentStatus.Pending))
            .Limit(limit)
            .ToListAsync(ct);
        return docs.Select(Map).ToList();
    }

    public async Task AddAsync(Document document, CancellationToken ct = default)
        => await _col.InsertOneAsync(MapToDoc(document), cancellationToken: ct);

    public async Task UpdateAsync(Document document, CancellationToken ct = default)
        => await _col.ReplaceOneAsync(d => d.Id == document.Id.ToString(), MapToDoc(document), cancellationToken: ct);

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
        => await _col.DeleteOneAsync(d => d.Id == id.ToString(), ct);

    private static Document Map(DocumentRecord r)
    {
        var doc = (Document)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Document));
        typeof(NexusAI.SharedKernel.Domain.Entity).GetProperty("Id")!.SetValue(doc, Guid.Parse(r.Id));
        typeof(Document).GetProperty("KnowledgeBaseId")!.SetValue(doc, Guid.Parse(r.KnowledgeBaseId));
        typeof(Document).GetProperty("FileName")!.SetValue(doc, r.FileName);
        typeof(Document).GetProperty("ContentType")!.SetValue(doc, r.ContentType);
        typeof(Document).GetProperty("FileSizeBytes")!.SetValue(doc, r.FileSizeBytes);
        typeof(Document).GetProperty("StoragePath")!.SetValue(doc, r.StoragePath);
        typeof(Document).GetProperty("Status")!.SetValue(doc, Enum.Parse<DocumentStatus>(r.Status));
        typeof(Document).GetProperty("ChunkCount")!.SetValue(doc, r.ChunkCount);
        typeof(Document).GetProperty("CreatedAt")!.SetValue(doc, r.CreatedAt);
        typeof(Document).GetProperty("ProcessedAt")!.SetValue(doc, r.ProcessedAt);
        return doc;
    }

    private static DocumentRecord MapToDoc(Document d) => new()
    {
        Id = d.Id.ToString(),
        KnowledgeBaseId = d.KnowledgeBaseId.ToString(),
        FileName = d.FileName,
        ContentType = d.ContentType,
        FileSizeBytes = d.FileSizeBytes,
        StoragePath = d.StoragePath,
        Status = d.Status.ToString(),
        ChunkCount = d.ChunkCount,
        ErrorMessage = d.ErrorMessage,
        CreatedAt = d.CreatedAt,
        ProcessedAt = d.ProcessedAt
    };
}
