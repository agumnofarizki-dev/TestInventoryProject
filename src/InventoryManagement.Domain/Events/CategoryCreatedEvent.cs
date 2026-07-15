namespace InventoryManagement.Domain.Events;

public sealed record CategoryCreatedEvent(
    Guid CategoryId,
    string Name) : DomainEvent;
