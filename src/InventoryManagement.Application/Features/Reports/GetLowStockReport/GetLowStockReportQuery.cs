using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Reports.GetLowStockReport;

/// <summary>
/// MediatR query returning a paginated list of products where
/// <c>CurrentStock &lt;= LowStockThreshold</c>, optionally filtered by
/// category and/or supplier.
/// Results are sorted by <c>CurrentStock ASC</c> (most critical first), then
/// alphabetically by product name.
/// </summary>
public sealed record GetLowStockReportQuery(
    Guid? CategoryId,
    Guid? SupplierId,
    int   PageNumber,
    int   PageSize
) : IQuery<PagedResult<LowStockReportResponse>>;
