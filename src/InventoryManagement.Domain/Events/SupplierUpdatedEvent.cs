namespace InventoryManagement.Domain.Events;

public sealed record SupplierUpdatedEvent(
    Guid SupplierId,
    string Name) : DomainEvent;
