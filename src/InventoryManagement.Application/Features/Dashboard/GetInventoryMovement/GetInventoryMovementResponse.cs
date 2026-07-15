namespace InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;

/// <summary>
/// Container returned by the Inventory Movement query.
/// </summary>
/// <param name="Period">The requested grouping: <c>"Daily"</c>, <c>"Weekly"</c>, or <c>"Monthly"</c>.</param>
/// <param name="DateFrom">The applied start-date filter, or <c>null</c> when no filter was supplied.</param>
/// <param name="DateTo">The applied end-date filter, or <c>null</c> when no filter was supplied.</param>
/// <param name="DataPoints">Ordered list of aggregated movement data points.</param>
public sealed record GetInventoryMovementResponse(
    string                                   Period,
    DateTime?                                DateFrom,
    DateTime?                                DateTo,
    IReadOnlyList<InventoryMovementDataPoint> DataPoints);

/// <summary>
/// Aggregated stock movement data for a single time bucket.
/// </summary>
/// <param name="PeriodLabel">
/// Human-readable bucket label.
/// Format depends on the requested <c>Period</c>:
/// <list type="bullet">
///   <item><c>"Daily"</c>   → <c>"2024-01-15"</c></item>
///   <item><c>"Weekly"</c>  → <c>"2024-W03"</c>  (ISO 8601 week)</item>
///   <item><c>"Monthly"</c> → <c>"2024-01"</c></item>
/// </list>
/// </param>
/// <param name="TotalStockIn">Sum of all StockIn quantities within the bucket.</param>
/// <param name="TotalStockOut">Sum of all StockOut quantities within the bucket.</param>
/// <param name="NetMovement">
/// <c>TotalStockIn - TotalStockOut</c>.
/// Positive means net gain; negative means net reduction.
/// </param>
/// <param name="TransactionCount">Total number of transactions within the bucket.</param>
public sealed record InventoryMovementDataPoint(
    string PeriodLabel,
    int    TotalStockIn,
    int    TotalStockOut,
    int    NetMovement,
    int    TransactionCount);
