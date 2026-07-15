namespace InventoryManagement.Application.Features.Inventory.StockIn;

/// <summary>Returned on a successful stock-in operation.</summary>
public sealed record StockInResponse(
    Guid     TransactionId,
    Guid     ProductId,
    string   Sku,
    string   ProductName,
    int      Quantity,
    int      StockBefore,
    int      StockAfter,
    DateTime TransactionDate);
