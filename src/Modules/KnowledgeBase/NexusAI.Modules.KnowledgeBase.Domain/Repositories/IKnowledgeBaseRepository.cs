using NexusAI.Modules.KnowledgeBase.Domain.Aggregates;

namespace NexusAI.Modules.KnowledgeBase.Domain.Repositories;

public interface IKnowledgeBaseRepository
{
    Task<KnowledgeBase?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<KnowledgeBase>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken cancellationToken = default);
    Task AddAsync(KnowledgeBase knowledgeBase, CancellationToken cancellationToken = default);
    Task UpdateAsync(KnowledgeBase knowledgeBase, CancellationToken cancellationToken = default);
}

public interface IDocumentRepository
{
    Task<Document?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Document>> GetByKnowledgeBaseAsync(Guid knowledgeBaseId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Document>> GetPendingAsync(int limit = 50, CancellationToken cancellationToken = default);
    Task AddAsync(Document document, CancellationToken cancellationToken = default);
    Task UpdateAsync(Document document, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
