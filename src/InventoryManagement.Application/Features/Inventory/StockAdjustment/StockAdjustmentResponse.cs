namespace InventoryManagement.Application.Features.Inventory.StockAdjustment;

/// <summary>Returned on a successful stock adjustment operation.</summary>
public sealed record StockAdjustmentResponse(
    Guid     TransactionId,
    Guid     ProductId,
    string   Sku,
    string   ProductName,
    string   TransactionType,
    int      Quantity,
    int      StockBefore,
    int      StockAfter,
    DateTime TransactionDate);
