namespace InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;

/// <summary>
/// Single inventory activity item in the "Recent Transactions" dashboard widget.
///
/// Uses <c>init</c>-property style to support manual projection from LINQ results.
/// <c>CreatedByName</c> is resolved via a LEFT JOIN to the Users table and may be
/// <c>null</c> if the originating user record no longer exists.
/// </summary>
public sealed record GetRecentTransactionsResponse
{
    public Guid     Id              { get; init; }
    public Guid     ProductId       { get; init; }
    public string   ProductName     { get; init; } = default!;
    public string   ProductSku      { get; init; } = default!;

    /// <summary>
    /// Transaction direction: <c>"StockIn"</c> or <c>"StockOut"</c>.
    /// Stored as a VARCHAR in the database; surfaced here as a human-readable string.
    /// </summary>
    public string   TransactionType { get; init; } = default!;

    public int      Quantity        { get; init; }
    public int      StockBefore     { get; init; }
    public int      StockAfter      { get; init; }
    public string?  ReferenceNumber { get; init; }
    public DateTime TransactionDate { get; init; }

    /// <summary>ID of the user who performed the operation.</summary>
    public Guid     CreatedBy       { get; init; }

    /// <summary>
    /// Full name of the user who performed the operation, resolved via
    /// a LEFT JOIN to the <c>users</c> table.  Null when the user record
    /// is not found (e.g. identity data was not seeded in the test environment).
    /// </summary>
    public string?  CreatedByName   { get; init; }
}
