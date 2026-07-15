namespace InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;

/// <summary>
/// Per-product inventory movement summary returned by <see cref="GetInventoryMovementReportQuery"/>.
///
/// <para>
/// <strong>Opening / Closing Stock:</strong>
/// Derived from the <c>StockBefore</c> of the earliest transaction and the
/// <c>StockAfter</c> of the latest transaction within the queried date range.
/// When no date range is applied these represent the all-time first and last
/// recorded stock levels.
/// </para>
///
/// <para>
/// <strong>Adjustment:</strong>
/// The current domain model does not have a dedicated Adjustment transaction type;
/// adjustments are recorded as <c>StockIn</c> or <c>StockOut</c> movements.
/// This field is reserved for future use and will always be <c>0</c>.
/// </para>
/// </summary>
public sealed record InventoryMovementReportResponse(
    Guid   ProductId,
    string ProductSku,
    string ProductName,
    int    OpeningStock,
    int    QuantityIn,
    int    QuantityOut,
    int    Adjustment,
    int    ClosingStock
);
