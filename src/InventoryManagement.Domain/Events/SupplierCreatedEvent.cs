namespace InventoryManagement.Domain.Events;

public sealed record SupplierCreatedEvent(
    Guid SupplierId,
    string Name,
    string Email) : DomainEvent;
