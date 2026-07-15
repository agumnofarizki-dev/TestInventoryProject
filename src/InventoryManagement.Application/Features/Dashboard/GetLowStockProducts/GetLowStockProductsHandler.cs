using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;

/// <summary>
/// Handles <see cref="GetLowStockProductsQuery"/>.
///
/// <para>
/// Filters products where <c>CurrentStock &lt;= LowStockThreshold</c>,
/// sorts by <c>CurrentStock ASC</c> (most critical products first),
/// and uses <c>ProjectTo&lt;T&gt;()</c> to push column selection into SQL.
/// </para>
///
/// <para>
/// <strong>Recommended for Redis caching</strong> — only invalidated on
/// StockIn / StockOut / StockAdjustment events.
/// </para>
/// </summary>
public sealed class GetLowStockProductsHandler
    : IQueryHandler<GetLowStockProductsQuery, PagedResult<GetLowStockProductsResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetLowStockProductsHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<GetLowStockProductsResponse>>> Handle(
        GetLowStockProductsQuery query,
        CancellationToken        cancellationToken)
    {
        var baseQuery = _context.Products
            .AsNoTracking()
            .Where(p => p.CurrentStock <= p.LowStockThreshold)
            .OrderBy(p => p.CurrentStock)   // most critical (lowest stock) first
            .ThenBy(p => p.Name);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetLowStockProductsResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetLowStockProductsResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
