using NexusAI.SharedKernel.Domain;

namespace NexusAI.Modules.Identity.Domain.Events;

public sealed record UserRegisteredEvent(
    Guid UserId,
    string Email,
    Guid WorkspaceId) : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public sealed record WorkspaceCreatedEvent(
    Guid WorkspaceId,
    string WorkspaceName,
    Guid OwnerId) : IDomainEvent
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}
