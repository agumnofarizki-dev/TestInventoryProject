using InventoryManagement.Application.Interfaces;

namespace InventoryManagement.Application.CacheKeys;

/// <summary>
/// Strongly-typed cache key factory for the Product domain.
///
/// <para>
/// All cache keys used by product queries and command-side invalidation are
/// defined here. Using this class instead of inline string literals ensures:
/// <list type="bullet">
///   <item>Consistent key format across queries and handlers.</item>
///   <item>A single place to rename or restructure keys when needed.</item>
///   <item>Compiler-checked references — typos become compile errors.</item>
/// </list>
/// </para>
///
/// <para>
/// Key layout:
/// <code>
///   "Product:{id}"               — single product by primary key
///   "Products:page:{p}:{s}"      — paged product list
/// </code>
/// The plural <c>"Products:"</c> prefix groups all list variations so that a
/// single <see cref="ICacheService.RemoveByPrefixAsync"/> call invalidates every
/// page without touching individual-product entries.
/// </para>
/// </summary>
public static class ProductCacheKeys
{
    /// <summary>Prefix for all paged product-list entries. Used with <c>RemoveByPrefixAsync</c>.</summary>
    public const string ListPrefix = "Products:";

    /// <summary>Cache key for a single product fetched by its primary key.</summary>
    public static string ById(Guid id) => $"Product:{id}";

    /// <summary>Cache key for a page of the product list.</summary>
    public static string Paged(int pageNumber, int pageSize) =>
        $"Products:page:{pageNumber}:{pageSize}";

    // ── Invalidation helpers ──────────────────────────────────────────────────

    /// <summary>
    /// Invalidates all list pages. Call after <c>Create</c> when a new product
    /// changes every paged response but has no individual cache entry yet.
    /// </summary>
    public static Task InvalidateListsAsync(ICacheService cache, CancellationToken ct) =>
        cache.RemoveByPrefixAsync(ListPrefix, ct);

    /// <summary>
    /// Invalidates the individual product entry and all list pages.
    /// Call after <c>Update</c> or <c>Delete</c>.
    /// </summary>
    public static async Task InvalidateProductAsync(
        ICacheService     cache,
        Guid              productId,
        CancellationToken ct)
    {
        await cache.RemoveAsync(ById(productId), ct);
        await cache.RemoveByPrefixAsync(ListPrefix, ct);
    }
}
