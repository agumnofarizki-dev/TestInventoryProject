using InventoryManagement.Application.Interfaces;

namespace InventoryManagement.Application.CacheKeys;

/// <summary>
/// Strongly-typed cache key factory for the Dashboard domain.
///
/// <para>
/// Key layout:
/// <code>
///   "Dashboard:Summary"                — aggregate summary widget
///   "Dashboard:LowStock:page:{p}:{s}"  — paged low-stock product list
/// </code>
/// The <c>"Dashboard:LowStock:"</c> prefix enables bulk invalidation of all
/// low-stock pages via a single <c>RemoveByPrefixAsync</c> call when stock
/// levels change.
/// </para>
/// </summary>
public static class DashboardCacheKeys
{
    /// <summary>Prefix for all low-stock paged entries. Used with <c>RemoveByPrefixAsync</c>.</summary>
    public const string LowStockPrefix = "Dashboard:LowStock:";

    /// <summary>Cache key for the dashboard summary widget (totals, aggregate counts).</summary>
    public static string Summary() => "Dashboard:Summary";

    /// <summary>Cache key for a page of the low-stock product list.</summary>
    public static string LowStockPaged(int pageNumber, int pageSize) =>
        $"Dashboard:LowStock:page:{pageNumber}:{pageSize}";

    // ── Invalidation helpers ──────────────────────────────────────────────────

    /// <summary>
    /// Invalidates the summary and all low-stock pages.
    /// Call after any inventory-level change that affects dashboard totals.
    /// </summary>
    public static async Task InvalidateAllAsync(ICacheService cache, CancellationToken ct)
    {
        await cache.RemoveAsync(Summary(), ct);
        await cache.RemoveByPrefixAsync(LowStockPrefix, ct);
    }
}
