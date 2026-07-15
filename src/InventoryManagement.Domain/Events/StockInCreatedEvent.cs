namespace InventoryManagement.Domain.Events;

public sealed record StockInCreatedEvent(
    Guid TransactionId,
    Guid ProductId,
    string Sku,
    string ProductName,
    int Quantity,
    int StockBefore,
    int StockAfter,
    Guid? SupplierId,
    string? ReferenceNumber,
    DateTime TransactionDate) : DomainEvent;
