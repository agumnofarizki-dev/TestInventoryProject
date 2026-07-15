namespace InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;

/// <summary>
/// Single entry in the Top Moving Products chart — one product with its aggregated movement totals.
/// </summary>
/// <param name="ProductId">Unique identifier of the product.</param>
/// <param name="ProductName">Denormalised product name snapshot from the transaction ledger.</param>
/// <param name="ProductSku">Denormalised product SKU snapshot from the transaction ledger.</param>
/// <param name="TotalStockIn">Sum of all StockIn quantities in the requested date range.</param>
/// <param name="TotalStockOut">Sum of all StockOut quantities in the requested date range.</param>
/// <param name="TotalMovement">
/// Total units moved (<c>TotalStockIn + TotalStockOut</c>).
/// Used as the primary ranking metric.
/// </param>
/// <param name="TransactionCount">Number of individual transactions for this product.</param>
public sealed record GetTopMovingProductsResponse(
    Guid   ProductId,
    string ProductName,
    string ProductSku,
    int    TotalStockIn,
    int    TotalStockOut,
    int    TotalMovement,
    int    TransactionCount);
