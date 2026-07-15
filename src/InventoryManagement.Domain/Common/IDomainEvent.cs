namespace InventoryManagement.Domain.Common;

/// <summary>
/// Marker interface for all domain events. Placed in Common because BaseEntity
/// depends on it directly — keeping Common self-contained with no inbound dependencies.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredOn { get; }
}
