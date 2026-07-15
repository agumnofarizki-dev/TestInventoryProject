namespace InventoryManagement.Application.Features.Inventory.StockOut;

/// <summary>Returned on a successful stock-out operation.</summary>
public sealed record StockOutResponse(
    Guid     TransactionId,
    Guid     ProductId,
    string   Sku,
    string   ProductName,
    int      Quantity,
    int      StockBefore,
    int      StockAfter,
    DateTime TransactionDate);
