using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Category.Search;

/// <summary>
/// Handles <see cref="SearchCategoriesQuery"/>.
/// Matches the keyword case-insensitively against <c>Name</c> and <c>Description</c>.
/// Soft-deleted categories are excluded by the global query filter.
/// </summary>
public sealed class SearchCategoriesHandler
    : IQueryHandler<SearchCategoriesQuery, PagedResult<SearchCategoriesResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public SearchCategoriesHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<SearchCategoriesResponse>>> Handle(
        SearchCategoriesQuery query,
        CancellationToken     cancellationToken)
    {
        var normalised = query.Keyword.Trim().ToLowerInvariant();
        var pattern    = $"%{normalised}%";

        var baseQuery = _context.Categories
            .AsNoTracking()
            .Where(c =>
                EF.Functions.Like(c.Name.ToLower(), pattern) ||
                (c.Description != null &&
                 EF.Functions.Like(c.Description.ToLower(), pattern)))
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<SearchCategoriesResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<SearchCategoriesResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
