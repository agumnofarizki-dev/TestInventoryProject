using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Reports.GetStockBalanceReport;

/// <summary>
/// MediatR query returning a paginated stock balance snapshot for every active product.
/// Results are sorted alphabetically by product name.
/// </summary>
public sealed record GetStockBalanceReportQuery(
    int PageNumber,
    int PageSize
) : IQuery<PagedResult<StockBalanceReportResponse>>;
