namespace InventoryManagement.Domain.Events;

public sealed record SupplierDeletedEvent(
    Guid SupplierId,
    string Name) : DomainEvent;
