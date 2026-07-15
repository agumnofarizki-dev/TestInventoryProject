using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Reports.GetProductReport;

/// <summary>
/// MediatR query returning a paginated, filtered product report.
/// Supports full-text search (name/SKU), category filter, supplier filter,
/// and product status filter. Results are sorted alphabetically by product name.
/// </summary>
public sealed record GetProductReportQuery(
    string? Search,
    Guid?   CategoryId,
    Guid?   SupplierId,
    string? Status,
    int     PageNumber,
    int     PageSize
) : IQuery<PagedResult<ProductReportResponse>>;
