using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Product.GetProducts;

/// <summary>
/// Handles <see cref="GetProductsQuery"/> and returns a paginated,
/// name-sorted list of products as <c>Result&lt;PagedResult&lt;GetProductsResponse&gt;&gt;</c>.
///
/// <para>
/// <strong>Query strategy:</strong>
/// <list type="number">
///   <item>
///     Compose a base <see cref="IQueryable{T}"/> with <c>AsNoTracking()</c> and
///     <c>OrderBy(p =&gt; p.Name)</c>.  The soft-delete global query filter
///     (<c>HasQueryFilter(p =&gt; !p.IsDeleted)</c>) is applied automatically by
///     EF Core so deleted products are excluded without an explicit <c>Where</c>.
///   </item>
///   <item>
///     Issue a <c>CountAsync</c> on the base query to obtain the total record count
///     for the <see cref="PagedResult{T}"/> metadata.
///   </item>
///   <item>
///     Apply <c>Skip / Take</c> for the requested page window, then use
///     <c>ProjectTo&lt;GetProductsResponse&gt;</c> to push the column selection
///     into the SQL <c>SELECT</c> clause — only the columns present in
///     <see cref="GetProductsResponse"/> are transferred from the database.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Why <c>AsNoTracking()</c>:</strong>
/// This is a read-only query; the handler never calls <c>SaveChangesAsync()</c>.
/// Skipping EF Core's change-tracker eliminates per-entity snapshot allocations,
/// reducing memory pressure and improving throughput on high-frequency read paths.
/// </para>
///
/// <para>
/// <strong>Why <c>ProjectTo&lt;T&gt;()</c> instead of <c>Include()</c> + <c>Map()</c>:</strong>
/// <c>ProjectTo</c> generates a single SQL <c>SELECT</c> that requests only the
/// columns present in the target DTO.  <c>Include()</c> would load every column
/// and every related image row into memory before the mapping step discards them.
/// For a paginated list of 20 products this difference is already measurable;
/// at 100 products per page or millions of total rows it is significant.
/// </para>
/// </summary>
public sealed class GetProductsHandler
    : IQueryHandler<GetProductsQuery, PagedResult<GetProductsResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetProductsHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<GetProductsResponse>>> Handle(
        GetProductsQuery  query,
        CancellationToken cancellationToken)
    {
        // Base query — soft-delete filter is applied automatically by EF Core.
        // AsNoTracking() — no entity snapshots needed for a read-only path.
        var baseQuery = _context.Products
            .AsNoTracking()
            .OrderBy(p => p.Name);  // default sort: Name ASC

        // Count first so TotalCount reflects the full filtered set.
        var totalCount = await baseQuery.CountAsync(cancellationToken);

        // ProjectTo pushes value-object unwrapping and IsLowStock computation
        // into the SQL SELECT — no full entity materialisation required.
        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetProductsResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetProductsResponse>.Create(
            items,
            totalCount,
            query.PageNumber,
            query.PageSize);
    }
}
