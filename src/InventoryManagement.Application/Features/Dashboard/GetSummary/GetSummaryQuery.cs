using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Dashboard.GetSummary;

/// <summary>
/// MediatR query for the Dashboard Summary widget.
/// Returns aggregate counts and totals across Products, Categories, Suppliers and Inventory.
/// No parameters — always returns current state.
/// Cached for the duration configured by <see cref="CacheOptions.DashboardExpiration"/>;
/// the single fixed key is invalidated by any write that affects the summarised totals.
/// </summary>
public sealed record GetSummaryQuery : ICacheableQuery<GetSummaryResponse>
{
    public string               CacheKey        => DashboardCacheKeys.Summary();
    public CacheExpirationPolicy ExpirationPolicy => CacheExpirationPolicy.Dashboard;
    public bool                 SkipCache        => false;
}
