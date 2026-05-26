namespace NexusAI.SharedKernel.Domain;

/// <summary>
/// Generic base class for aggregate roots. Aggregates are the consistency
/// boundaries in our domain model. All state changes must go through the root.
/// </summary>
public abstract class AggregateRoot<TId> : Entity<TId>
    where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id) : base(id) { }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void Raise(IDomainEvent domainEvent)
        => _domainEvents.Add(domainEvent);

    protected void RaiseDomainEvent(IDomainEvent domainEvent)
        => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents()
        => _domainEvents.Clear();
}

/// <summary>
/// Convenience base for aggregates whose identity is a <see cref="Guid"/>.
/// Modules can inherit this directly: <c>public sealed class User : AggregateRoot</c>.
/// </summary>
public abstract class AggregateRoot : AggregateRoot<Guid>
{
    protected AggregateRoot() : base(Guid.Empty) { }
}
