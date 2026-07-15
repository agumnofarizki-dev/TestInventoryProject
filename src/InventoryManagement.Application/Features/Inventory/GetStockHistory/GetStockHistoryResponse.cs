namespace InventoryManagement.Application.Features.Inventory.GetStockHistory;

/// <summary>
/// Transaction entry returned in the paginated stock history list.
///
/// Uses <c>init</c>-property style so that AutoMapper's ProjectTo can generate
/// a MemberInitExpression (positional records do not have a default constructor).
/// </summary>
public sealed record GetStockHistoryResponse
{
    public Guid     Id              { get; init; }
    public Guid     ProductId       { get; init; }
    public string   ProductSku      { get; init; } = default!;
    public string   ProductName     { get; init; } = default!;
    public string   Type            { get; init; } = default!;
    public int      Quantity        { get; init; }
    public int      StockBefore     { get; init; }
    public int      StockAfter      { get; init; }
    public string?  ReferenceNumber { get; init; }
    public string?  Notes           { get; init; }
    public Guid?    SupplierId      { get; init; }
    public DateTime TransactionDate { get; init; }
    public Guid     CreatedBy       { get; init; }
}
