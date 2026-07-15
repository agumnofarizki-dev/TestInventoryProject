using AutoMapper;
using AutoMapper.QueryableExtensions;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Inventory.GetStockHistory;

/// <summary>
/// Handles <see cref="GetStockHistoryQuery"/>.
/// Returns a paginated, date-descending list of inventory transactions with optional filters.
/// </summary>
public sealed class GetStockHistoryHandler
    : IQueryHandler<GetStockHistoryQuery, PagedResult<GetStockHistoryResponse>>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetStockHistoryHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<PagedResult<GetStockHistoryResponse>>> Handle(
        GetStockHistoryQuery query,
        CancellationToken    cancellationToken)
    {
        TransactionType? typeFilter = null;
        if (query.TransactionType is not null &&
            Enum.TryParse<TransactionType>(query.TransactionType, ignoreCase: true, out var parsed))
        {
            typeFilter = parsed;
        }

        var dateFrom = query.DateFrom.HasValue
            ? DateTime.SpecifyKind(query.DateFrom.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var dateTo = query.DateTo.HasValue
            ? DateTime.SpecifyKind(query.DateTo.Value, DateTimeKind.Utc)
            : (DateTime?)null;

        var baseQuery = _context.InventoryTransactions
            .AsNoTracking()
            .Where(t => !query.ProductId.HasValue   || t.ProductId == query.ProductId.Value)
            .Where(t => !typeFilter.HasValue         || t.Type == typeFilter.Value)
            .Where(t => !dateFrom.HasValue           || t.TransactionDate >= dateFrom.Value)
            .Where(t => !dateTo.HasValue             || t.TransactionDate <= dateTo.Value)
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.Id);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ProjectTo<GetStockHistoryResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return PagedResult<GetStockHistoryResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
