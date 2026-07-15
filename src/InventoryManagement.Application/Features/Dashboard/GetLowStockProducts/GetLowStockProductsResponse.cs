namespace InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;

/// <summary>
/// Single item in the low-stock dashboard widget list.
///
/// Uses <c>init</c>-property style so AutoMapper's <c>ProjectTo&lt;T&gt;()</c>
/// can generate a <c>MemberInitExpression</c> with a parameterless constructor.
/// </summary>
public sealed record GetLowStockProductsResponse
{
    public Guid   Id                { get; init; }
    public string Sku               { get; init; } = default!;
    public string Name              { get; init; } = default!;
    public int    CurrentStock      { get; init; }
    public int    LowStockThreshold { get; init; }

    /// <summary>How many units below the threshold (<c>LowStockThreshold - CurrentStock</c>).</summary>
    public int    StockDeficit      { get; init; }

    /// <summary>Product lifecycle state: <c>"Active"</c>, <c>"Inactive"</c>, or <c>"Discontinued"</c>.</summary>
    public string Status            { get; init; } = default!;
}
