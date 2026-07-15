namespace InventoryManagement.Application.Features.Inventory.StockAdjustment;

/// <summary>HTTP request body for POST /api/v1/inventory/adjustment.</summary>
public sealed record StockAdjustmentRequest(
    Guid    ProductId,
    int     Quantity,
    bool    IsIncrease,
    string  Reason);
