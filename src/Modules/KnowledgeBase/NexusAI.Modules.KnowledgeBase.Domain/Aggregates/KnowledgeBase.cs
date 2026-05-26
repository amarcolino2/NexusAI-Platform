using NexusAI.SharedKernel.Domain;
using NexusAI.Modules.KnowledgeBase.Domain.Events;

namespace NexusAI.Modules.KnowledgeBase.Domain.Aggregates;

public sealed class KnowledgeBase : AggregateRoot
{
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Guid WorkspaceId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private KnowledgeBase() { }

    public static KnowledgeBase Create(string name, string description, Guid workspaceId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("INVALID_NAME", "Knowledge base name cannot be empty.");

        var kb = new KnowledgeBase
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Description = description.Trim(),
            WorkspaceId = workspaceId,
            CreatedAt = DateTime.UtcNow
        };

        kb.RaiseDomainEvent(new KnowledgeBaseCreatedEvent(kb.Id, name, workspaceId));
        return kb;
    }

    public void Delete()
    {
        IsActive = false;
        UpdatedAt = DateTime.UtcNow;
    }
}
