namespace InventoryManagement.Domain.Events;

public sealed record CategoryUpdatedEvent(
    Guid CategoryId,
    string Name) : DomainEvent;
