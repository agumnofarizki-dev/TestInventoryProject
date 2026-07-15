using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Supplier.GetSuppliers;

/// <summary>
/// Handles <see cref="GetSuppliersQuery"/>.
/// Returns a paginated, name-sorted list of active suppliers.
/// Soft-deleted suppliers are excluded automatically by the global query filter.
/// Uses <c>ProjectTo&lt;T&gt;()</c> to push column selection into the SQL SELECT.
/// </summary>
public sealed class GetSuppliersHandler
    : IQueryHandler<GetSuppliersQuery, PagedResult<GetSuppliersResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetSuppliersHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<GetSuppliersResponse>>> Handle(
        GetSuppliersQuery query,
        CancellationToken cancellationToken)
    {
        var baseQuery = _context.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetSuppliersResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetSuppliersResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
