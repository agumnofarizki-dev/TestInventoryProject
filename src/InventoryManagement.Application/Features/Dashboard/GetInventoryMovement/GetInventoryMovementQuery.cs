using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;

/// <summary>
/// MediatR query for the Inventory Movement chart widget.
/// Returns aggregated StockIn / StockOut totals grouped by the requested time period.
/// </summary>
/// <param name="Period">Grouping granularity: <c>"Daily"</c>, <c>"Weekly"</c>, or <c>"Monthly"</c>.</param>
/// <param name="DateFrom">Optional inclusive start of the date range.</param>
/// <param name="DateTo">Optional inclusive end of the date range.</param>
public sealed record GetInventoryMovementQuery(
    string    Period,
    DateTime? DateFrom,
    DateTime? DateTo
) : IQuery<GetInventoryMovementResponse>;
