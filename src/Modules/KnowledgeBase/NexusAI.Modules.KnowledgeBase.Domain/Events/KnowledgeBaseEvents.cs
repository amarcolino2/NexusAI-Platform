using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.KnowledgeBase.Domain.Events;

public sealed record KnowledgeBaseCreatedEvent(
    Guid KnowledgeBaseId,
    string Name,
    Guid WorkspaceId) : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record DocumentUploadedEvent(
    Guid DocumentId,
    Guid KnowledgeBaseId,
    string FileName) : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record DocumentProcessedEvent(
    Guid DocumentId,
    Guid KnowledgeBaseId,
    int ChunkCount) : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
