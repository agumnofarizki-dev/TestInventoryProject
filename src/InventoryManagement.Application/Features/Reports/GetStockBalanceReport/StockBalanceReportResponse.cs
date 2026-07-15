namespace InventoryManagement.Application.Features.Reports.GetStockBalanceReport;

/// <summary>
/// Stock balance snapshot for a single product.
///
/// <para>
/// <strong>StockStatus</strong> is computed from <c>CurrentStock</c> vs
/// <c>MinimumStock</c>:
/// <list type="bullet">
///   <item><c>Out of Stock</c> — CurrentStock == 0</item>
///   <item><c>Low Stock</c>    — 0 &lt; CurrentStock &lt;= MinimumStock</item>
///   <item><c>In Stock</c>     — CurrentStock &gt; MinimumStock</item>
/// </list>
/// </para>
/// </summary>
public sealed record StockBalanceReportResponse
{
    public required Guid    ProductId    { get; init; }
    public required string  Sku          { get; init; }
    public required string  ProductName  { get; init; }
    public required string  CategoryName { get; init; }
    public          string? SupplierName { get; init; }
    public required int     CurrentStock { get; init; }
    public required int     MinimumStock { get; init; }
    public required string  StockStatus  { get; init; }
}
