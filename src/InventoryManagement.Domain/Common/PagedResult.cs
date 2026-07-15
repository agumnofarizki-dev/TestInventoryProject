namespace InventoryManagement.Domain.Common;

/// <summary>
/// Carries a page of query results together with the metadata the UI needs
/// to render a pagination control (current page, total records, etc.).
/// Returned directly from query handlers — never produced by domain entities.
/// </summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; }
    public int TotalCount { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalPages { get; }
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;

    public PagedResult(IReadOnlyList<T> items, int totalCount, int page, int pageSize)
    {
        Items = items;
        TotalCount = totalCount;
        Page = page;
        PageSize = pageSize;
        TotalPages = pageSize > 0 ? (int)Math.Ceiling(totalCount / (double)pageSize) : 0;
    }

    /// <summary>
    /// Creates an empty page — useful as a safe default in queries that return
    /// no results.
    /// </summary>
    public static PagedResult<T> Empty(int page = 1, int pageSize = 10) =>
        new(Array.Empty<T>(), 0, page, pageSize);
}
