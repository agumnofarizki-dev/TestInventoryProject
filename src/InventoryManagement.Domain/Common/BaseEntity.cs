namespace InventoryManagement.Domain.Common;

/// <summary>
/// Base class for every domain entity.
/// Provides identity (UUID generated at construction) and the domain event
/// infrastructure used by aggregate roots to communicate state changes.
/// </summary>
public abstract class BaseEntity
{
    private readonly List<IDomainEvent> _domainEvents = new();

    /// <summary>Globally unique identifier. Generated at construction — never assigned externally.</summary>
    public Guid Id { get; private set; }

    /// <summary>
    /// Read-only snapshot of raised events. Consumed by the Infrastructure layer
    /// after SaveChangesAsync and then cleared via ClearDomainEvents().
    /// </summary>
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected BaseEntity() => Id = Guid.NewGuid();

    /// <summary>Called by aggregate root methods to record a state-change event.</summary>
    protected void RaiseDomainEvent(IDomainEvent domainEvent) =>
        _domainEvents.Add(domainEvent);

    /// <summary>Called by IDomainEventDispatcher after all events have been dispatched.</summary>
    public void ClearDomainEvents() => _domainEvents.Clear();
}
