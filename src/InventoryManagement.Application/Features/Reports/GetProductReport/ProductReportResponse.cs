namespace InventoryManagement.Application.Features.Reports.GetProductReport;

/// <summary>Full product details row returned by the Product Report.</summary>
public sealed record ProductReportResponse
{
    public required Guid     Id                { get; init; }
    public required string   Sku               { get; init; }
    public required string   Name              { get; init; }
    public          string?  Description       { get; init; }
    public required string   CategoryName      { get; init; }
    public          string?  SupplierName      { get; init; }
    public required decimal  Price             { get; init; }
    public          decimal? CostPrice         { get; init; }
    public required int      CurrentStock      { get; init; }
    public required int      LowStockThreshold { get; init; }
    public required string   Status            { get; init; }
}
