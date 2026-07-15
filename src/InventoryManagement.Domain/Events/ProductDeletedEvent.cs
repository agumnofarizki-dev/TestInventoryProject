namespace InventoryManagement.Domain.Events;

public sealed record ProductDeletedEvent(
    Guid ProductId,
    string Sku,
    string Name) : DomainEvent;
