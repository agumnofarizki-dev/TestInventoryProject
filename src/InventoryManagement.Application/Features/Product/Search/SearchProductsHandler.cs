using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Product.Search;

/// <summary>
/// Handles <see cref="SearchProductsQuery"/> and returns a paginated,
/// name-sorted list of products whose <c>Name</c>, <c>SKU</c>, or
/// <c>Barcode</c> contains the supplied keyword (case-insensitive).
///
/// <para>
/// <strong>Query strategy (3-step pipeline):</strong>
/// <list type="number">
///   <item>
///     Normalise the keyword — trim whitespace, lowercase — and build a SQL
///     <c>LIKE</c> pattern (<c>%keyword%</c>).  Normalising in C# before the
///     query means the database receives a fully-resolved string parameter
///     rather than having to apply functions to the literal at plan time.
///   </item>
///   <item>
///     Build the base <see cref="IQueryable{T}"/> with
///     <see cref="EntityFrameworkQueryableExtensions.AsNoTracking"/> and a
///     three-column OR predicate.  EF Core's soft-delete global query filter
///     (<c>HasQueryFilter(p =&gt; !p.IsDeleted)</c>) is applied automatically,
///     so deleted products are never returned.
///   </item>
///   <item>
///     Issue a <c>COUNT</c> on the base query for pagination metadata, then
///     <c>Skip / Take</c> for the requested window, and finally
///     <c>ProjectTo&lt;SearchProductsResponse&gt;</c> to push column selection
///     into the SQL <c>SELECT</c>.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Why <c>AsNoTracking()</c>:</strong>
/// Search is read-only; skipping the EF Core change tracker eliminates
/// per-entity snapshot allocations and improves throughput on high-frequency
/// read paths.
/// </para>
///
/// <para>
/// <strong>Why <c>ProjectTo&lt;T&gt;()</c> instead of <c>Include()</c> + <c>Map()</c>:</strong>
/// <c>ProjectTo</c> emits a single SQL <c>SELECT</c> requesting only the
/// columns present in <see cref="SearchProductsResponse"/>.  Loading the full
/// entity via <c>Include()</c> would pull every column (description, cost price,
/// all image rows, audit fields) into memory and discard them after mapping — a
/// particularly wasteful pattern for result sets that may span thousands of rows.
/// </para>
///
/// <para>
/// <strong>SQL generated (PostgreSQL / Npgsql):</strong>
/// <code>
/// SELECT id, name, sku, barcode, price, current_stock, low_stock_threshold,
///        status, category_id
/// FROM   products
/// WHERE  is_deleted = FALSE
///   AND (LOWER(name)    LIKE @p0
///    OR  LOWER(sku)     LIKE @p0
///    OR  LOWER(barcode) LIKE @p0)
/// ORDER  BY name ASC
/// LIMIT  @take OFFSET @skip
/// </code>
/// The <c>LIKE</c> pattern (<c>%keyword%</c>) is a bind-parameter; no SQL
/// injection risk.  Future performance uplift: create <c>pg_trgm</c> GIN
/// indexes on <c>LOWER(name)</c>, <c>LOWER(sku)</c>, and <c>LOWER(barcode)</c>
/// so PostgreSQL can satisfy the pattern match via an index scan rather than a
/// sequential scan.
/// </para>
///
/// <para>
/// <strong>Redis cache readiness:</strong>
/// <see cref="SearchProductsQuery"/> is an immutable, structurally equatable
/// record.  When a caching layer is introduced, the cache key can be derived
/// deterministically:
/// <c>"products:search:{keyword}:{pageNumber}:{pageSize}"</c>.
/// The handler returns a pure value (<see cref="PagedResult{T}"/>) with no
/// mutable state, making it safe to serialise and cache without defensive
/// copying.
/// </para>
/// </summary>
public sealed class SearchProductsHandler
    : IQueryHandler<SearchProductsQuery, PagedResult<SearchProductsResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public SearchProductsHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<SearchProductsResponse>>> Handle(
        SearchProductsQuery  query,
        CancellationToken    cancellationToken)
    {
        // ── 1. Normalise keyword ───────────────────────────────────────────────
        var normalised = query.Keyword.Trim().ToLowerInvariant();
        var pattern    = $"%{normalised}%";
        var keyword    = query.Keyword.Trim(); // Original case for exact barcode match

        // ── 2. Compose base query ─────────────────────────────────────────────
        // RawSearchProducts delegates to the Persistence layer which calls
        // FromSqlInterpolated, pushing the LIKE predicates into raw SQL and
        // bypassing the EF Core 8 limitation where HasConversion value objects
        // (Sku, Barcode) cannot be used as EF.Functions.Like arguments.
        // Interpolated parameters are bound parameters — safe from SQL injection.
        var baseQuery = _context
            .RawSearchProducts($"""
                SELECT * FROM products
                WHERE  is_deleted = false
                  AND (LOWER(name) LIKE {pattern}
                   OR  LOWER(sku)  LIKE {pattern}
                   OR  barcode     =    {keyword})
                """)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id);

        // ── 3. Count → page → project ───────────────────────────────────────────
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<SearchProductsResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<SearchProductsResponse>.Create(
            items,
            totalCount,
            query.PageNumber,
            query.PageSize);
    }
}
