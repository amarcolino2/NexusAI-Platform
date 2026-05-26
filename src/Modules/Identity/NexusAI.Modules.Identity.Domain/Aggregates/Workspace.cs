using NexusAI.SharedKernel.Domain;
using NexusAI.Modules.Identity.Domain.ValueObjects;
using NexusAI.Modules.Identity.Domain.Events;

namespace NexusAI.Modules.Identity.Domain.Aggregates;

public sealed class Workspace : AggregateRoot
{
    public WorkspaceName Name { get; private set; } = null!;
    public Guid OwnerId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private Workspace() { }

    public static Workspace Create(WorkspaceName name, Guid ownerId)
    {
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Name = name,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow
        };

        workspace.RaiseDomainEvent(new WorkspaceCreatedEvent(workspace.Id, name.Value, ownerId));
        return workspace;
    }

    public void Rename(WorkspaceName newName)
    {
        Name = newName;
        UpdatedAt = DateTime.UtcNow;
    }
}
