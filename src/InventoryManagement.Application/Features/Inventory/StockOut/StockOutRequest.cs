namespace InventoryManagement.Application.Features.Inventory.StockOut;

/// <summary>HTTP request body for POST /api/v1/inventory/stock-out.</summary>
public sealed record StockOutRequest(
    Guid     ProductId,
    int      Quantity,
    string?  ReferenceNumber,
    string?  Notes);
