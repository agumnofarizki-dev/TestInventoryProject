namespace InventoryManagement.Application.Features.Inventory.GetCurrentStock;

/// <summary>
/// Stock-level projection for a single product.
///
/// Uses <c>init</c>-property style so that AutoMapper's ProjectTo can generate
/// a MemberInitExpression (positional records do not have a default constructor).
/// </summary>
public sealed record GetCurrentStockResponse
{
    public Guid   Id                { get; init; }
    public string Sku               { get; init; } = default!;
    public string Name              { get; init; } = default!;
    public int    CurrentStock      { get; init; }
    public int    LowStockThreshold { get; init; }
    public string Status            { get; init; } = default!;
    public bool   IsLowStock        { get; init; }
}
