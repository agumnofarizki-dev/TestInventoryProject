namespace InventoryManagement.Application.CacheKeys;

/// <summary>
/// Strongly-typed cache key factory for the Supplier domain.
///
/// <para>
/// Key layout (reserved for future use):
/// <code>
///   "Supplier:{id}"      — single supplier by primary key
///   "Suppliers:list"     — flat list of all active suppliers
/// </code>
/// </para>
/// </summary>
public static class SupplierCacheKeys
{
    /// <summary>Prefix for all supplier list entries. Used with <c>RemoveByPrefixAsync</c>.</summary>
    public const string ListPrefix = "Suppliers:";

    /// <summary>Cache key for a single supplier by its primary key.</summary>
    public static string ById(Guid id) => $"Supplier:{id}";

    /// <summary>Cache key for the full flat list of active suppliers.</summary>
    public static string List() => "Suppliers:list";
}
