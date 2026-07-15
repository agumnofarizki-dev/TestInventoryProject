namespace InventoryManagement.Application.Features.Reports.GetLowStockReport;

/// <summary>
/// A single low-stock product entry returned by the Low Stock Report.
/// <c>StockDeficit</c> = <c>LowStockThreshold − CurrentStock</c> indicates
/// how many units are needed to reach the minimum level.
/// </summary>
public sealed record LowStockReportResponse
{
    public required Guid    ProductId         { get; init; }
    public required string  Sku               { get; init; }
    public required string  ProductName       { get; init; }
    public required string  CategoryName      { get; init; }
    public          string? SupplierName      { get; init; }
    public required int     CurrentStock      { get; init; }
    public required int     LowStockThreshold { get; init; }
    public required int     StockDeficit      { get; init; }
}
