using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Category.GetCategories;

/// <summary>
/// Handles <see cref="GetCategoriesQuery"/>.
/// Returns a paginated, name-sorted list of active categories.
/// Soft-deleted categories are excluded automatically by the global query filter.
/// Uses <c>ProjectTo&lt;T&gt;()</c> to push column selection into the SQL SELECT.
/// </summary>
public sealed class GetCategoriesHandler
    : IQueryHandler<GetCategoriesQuery, PagedResult<GetCategoriesResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetCategoriesHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<GetCategoriesResponse>>> Handle(
        GetCategoriesQuery query,
        CancellationToken  cancellationToken)
    {
        var baseQuery = _context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetCategoriesResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetCategoriesResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
