namespace InventoryManagement.Domain.Events;

public sealed record ProductUpdatedEvent(
    Guid ProductId,
    string Sku,
    string Name) : DomainEvent;
