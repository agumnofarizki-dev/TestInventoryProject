namespace InventoryManagement.Application.Features.Inventory.StockIn;

/// <summary>HTTP request body for POST /api/v1/inventory/stock-in.</summary>
public sealed record StockInRequest(
    Guid     ProductId,
    int      Quantity,
    Guid?    SupplierId,
    string?  ReferenceNumber,
    string?  Notes);
