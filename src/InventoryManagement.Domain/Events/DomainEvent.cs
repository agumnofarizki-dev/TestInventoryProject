using InventoryManagement.Domain.Common;

namespace InventoryManagement.Domain.Events;

/// <summary>
/// Base abstract record for all domain events.
///
/// Why abstract record (not class)?
///   - Records provide structural equality out of the box, which simplifies
///     unit-test assertions on raised events.
///   - abstract prevents direct instantiation.
///
/// EventId and OccurredOn are set once in the protected constructor and are
/// { get; init; } so the synthesised copy constructor (used by record `with`)
/// can copy them. In practice we never use `with` on domain events.
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    protected DomainEvent()
    {
        EventId = Guid.NewGuid();
        OccurredOn = DateTime.UtcNow;
    }

    public Guid EventId { get; init; }
    public DateTime OccurredOn { get; init; }
}
