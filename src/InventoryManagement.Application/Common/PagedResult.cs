namespace InventoryManagement.Application.Common;

/// <summary>
/// Application-layer paged response carrying mapped DTOs.
///
/// <para>
/// Query handlers map a <see cref="Domain.Common.PagedResult{T}"/> of domain
/// entities (or a raw EF Core query with a count projection) to a
/// <see cref="PagedResult{T}"/> of DTOs using AutoMapper before returning it.
/// This ensures that domain entities never escape the Application boundary and
/// that API controllers receive fully-typed, serialisation-ready responses.
/// </para>
///
/// <para>
/// The Domain layer has its own <c>PagedResult&lt;T&gt;</c> for entity-level
/// pagination. This type is the Application-layer counterpart and is used
/// exclusively for DTO payloads.
/// </para>
///
/// <para>
/// Usage in a query handler:
/// <code>
///     var pagedEntities = await _repository.ListAsync(spec, cancellationToken);
///     var totalCount    = await _repository.CountAsync(countSpec, cancellationToken);
///     var dtos          = _mapper.Map&lt;List&lt;ProductDto&gt;&gt;(pagedEntities);
///
///     return PagedResult&lt;ProductDto&gt;.Create(dtos, totalCount, request.Page, request.PageSize);
/// </code>
/// </para>
/// </summary>
/// <typeparam name="T">The DTO type contained in this paged result.</typeparam>
public sealed class PagedResult<T>
{
    // ── Constructor ───────────────────────────────────────────────────────────

    private PagedResult(
        IReadOnlyList<T> items,
        int totalCount,
        int page,
        int pageSize)
    {
        Items = items;
        TotalCount = totalCount;
        Page = page;
        PageSize = pageSize;
        TotalPages = pageSize > 0 ? (int)Math.Ceiling(totalCount / (double)pageSize) : 0;
    }

    // ── Properties ────────────────────────────────────────────────────────────

    /// <summary>The DTOs on the current page.</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>Total number of records across all pages (before pagination is applied).</summary>
    public int TotalCount { get; }

    /// <summary>The 1-based page number of this result.</summary>
    public int Page { get; }

    /// <summary>Maximum number of items per page.</summary>
    public int PageSize { get; }

    /// <summary>Total number of pages calculated from <see cref="TotalCount"/> and <see cref="PageSize"/>.</summary>
    public int TotalPages { get; }

    /// <summary><c>true</c> when a previous page exists.</summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary><c>true</c> when a next page exists.</summary>
    public bool HasNextPage => Page < TotalPages;

    // ── Factories ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Creates a <see cref="PagedResult{T}"/> from an already-mapped list of DTOs.
    /// </summary>
    /// <param name="items">The DTOs for the current page.</param>
    /// <param name="totalCount">Total records across all pages.</param>
    /// <param name="page">Current 1-based page index.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    public static PagedResult<T> Create(
        IReadOnlyList<T> items,
        int totalCount,
        int page,
        int pageSize) =>
        new(items, totalCount, page, pageSize);

    /// <summary>
    /// Projects each item in a <see cref="Domain.Common.PagedResult{TSource}"/> of
    /// domain entities to <typeparamref name="T"/> using a selector function, without
    /// requiring AutoMapper (useful for simple projections or unit tests).
    /// </summary>
    public static PagedResult<T> From<TSource>(
        Domain.Common.PagedResult<TSource> source,
        Func<TSource, T> selector) =>
        new(
            source.Items.Select(selector).ToList(),
            source.TotalCount,
            source.Page,
            source.PageSize);

    /// <summary>
    /// Returns an empty paged result — useful as a default return value when no
    /// records match the query.
    /// </summary>
    public static PagedResult<T> Empty(int page = 1, int pageSize = 20) =>
        new([], totalCount: 0, page, pageSize);
}
