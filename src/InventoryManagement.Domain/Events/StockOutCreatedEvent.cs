namespace InventoryManagement.Domain.Events;

public sealed record StockOutCreatedEvent(
    Guid TransactionId,
    Guid ProductId,
    string Sku,
    string ProductName,
    int Quantity,
    int StockBefore,
    int StockAfter,
    string? ReferenceNumber,
    DateTime TransactionDate) : DomainEvent;
