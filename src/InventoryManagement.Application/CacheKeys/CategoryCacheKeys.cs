namespace InventoryManagement.Application.CacheKeys;

/// <summary>
/// Strongly-typed cache key factory for the Category domain.
///
/// <para>
/// Key layout (reserved for future use):
/// <code>
///   "Category:{id}"      — single category by primary key
///   "Categories:list"    — flat list of all active categories
/// </code>
/// </para>
/// </summary>
public static class CategoryCacheKeys
{
    /// <summary>Prefix for all category list entries. Used with <c>RemoveByPrefixAsync</c>.</summary>
    public const string ListPrefix = "Categories:";

    /// <summary>Cache key for a single category by its primary key.</summary>
    public static string ById(Guid id) => $"Category:{id}";

    /// <summary>Cache key for the full flat list of active categories.</summary>
    public static string List() => "Categories:list";
}
