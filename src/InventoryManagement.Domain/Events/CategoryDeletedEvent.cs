namespace InventoryManagement.Domain.Events;

public sealed record CategoryDeletedEvent(
    Guid CategoryId,
    string Name) : DomainEvent;
