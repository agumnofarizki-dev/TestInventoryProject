using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;

/// <summary>
/// MediatR query returning a paginated list of products whose stock is at or below the low-stock threshold.
/// Results are sorted by <c>CurrentStock ASC</c> (most critical first).
/// Cached per page for the duration configured by <see cref="CacheOptions.DashboardExpiration"/>.
/// </summary>
public sealed record GetLowStockProductsQuery(
    int PageNumber,
    int PageSize
) : ICacheableQuery<PagedResult<GetLowStockProductsResponse>>
{
    public string               CacheKey        => DashboardCacheKeys.LowStockPaged(PageNumber, PageSize);
    public CacheExpirationPolicy ExpirationPolicy => CacheExpirationPolicy.Dashboard;
    public bool                 SkipCache        => false;
}
