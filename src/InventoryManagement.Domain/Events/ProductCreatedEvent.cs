namespace InventoryManagement.Domain.Events;

public sealed record ProductCreatedEvent(
    Guid ProductId,
    string Sku,
    string Name,
    Guid CategoryId,
    Guid? SupplierId) : DomainEvent;
