namespace InventoryManagement.Application.CacheKeys;

/// <summary>
/// Strongly-typed cache key factory for the Inventory domain.
///
/// <para>
/// Key layout (reserved for future use):
/// <code>
///   "Inventory:transactions:page:{p}:{s}"  — paged inventory transactions
///   "Inventory:product:{id}"               — transactions for a specific product
/// </code>
/// </para>
/// </summary>
public static class InventoryCacheKeys
{
    /// <summary>Prefix for all inventory entries. Used with <c>RemoveByPrefixAsync</c>.</summary>
    public const string Prefix = "Inventory:";

    /// <summary>Cache key for a page of inventory transactions.</summary>
    public static string Paged(int pageNumber, int pageSize) =>
        $"Inventory:transactions:page:{pageNumber}:{pageSize}";

    /// <summary>Cache key for inventory transactions scoped to a single product.</summary>
    public static string ByProduct(Guid productId) => $"Inventory:product:{productId}";
}
