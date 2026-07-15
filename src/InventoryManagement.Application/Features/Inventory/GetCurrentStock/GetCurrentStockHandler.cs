using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Inventory.GetCurrentStock;

/// <summary>
/// Handles <see cref="GetCurrentStockQuery"/>.
/// Returns a paginated, name-sorted list of all non-deleted products with current stock levels.
/// Soft-deleted products are excluded automatically by the global query filter.
/// </summary>
public sealed class GetCurrentStockHandler
    : IQueryHandler<GetCurrentStockQuery, PagedResult<GetCurrentStockResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetCurrentStockHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<GetCurrentStockResponse>>> Handle(
        GetCurrentStockQuery query,
        CancellationToken    cancellationToken)
    {
        var baseQuery = _context.Products
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetCurrentStockResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetCurrentStockResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
