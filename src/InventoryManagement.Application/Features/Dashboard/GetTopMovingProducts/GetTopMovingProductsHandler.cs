using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;

/// <summary>
/// Handles <see cref="GetTopMovingProductsQuery"/>.
///
/// <para>
/// Groups <c>inventory_transactions</c> by product, computes conditional
/// aggregates for StockIn and StockOut volumes, then orders by
/// <c>TotalMovement DESC</c> and takes the top-N results. The entire
/// operation is pushed to the database as a single SQL GROUP BY query
/// with conditional SUM expressions — no full-table scan is required.
/// </para>
///
/// <para>
/// The denormalised <c>ProductName</c> and <c>ProductSku</c> columns on
/// <c>inventory_transactions</c> allow this query to return complete product
/// identity data without a JOIN to the <c>products</c> table, even for
/// soft-deleted products.
/// </para>
///
/// <para>
/// <strong>Recommended for Redis caching</strong> — invalidated on every
/// StockIn / StockOut / StockAdjustment event. A TTL of 5–10 minutes is
/// appropriate for the Top Moving Products widget.
/// </para>
/// </summary>
public sealed class GetTopMovingProductsHandler
    : IQueryHandler<GetTopMovingProductsQuery, IReadOnlyList<GetTopMovingProductsResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetTopMovingProductsHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<IReadOnlyList<GetTopMovingProductsResponse>>> Handle(
        GetTopMovingProductsQuery query,
        CancellationToken         cancellationToken)
    {
        var dateFrom = query.DateFrom.HasValue
            ? DateTime.SpecifyKind(query.DateFrom.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var dateTo = query.DateTo.HasValue
            ? DateTime.SpecifyKind(query.DateTo.Value, DateTimeKind.Utc)
            : (DateTime?)null;

        var data = await _context.InventoryTransactions
            .AsNoTracking()
            .Where(t => !dateFrom.HasValue || t.TransactionDate >= dateFrom.Value)
            .Where(t => !dateTo.HasValue   || t.TransactionDate <= dateTo.Value)
            .GroupBy(t => new { t.ProductId, t.ProductName, t.ProductSku })
            .Select(g => new
            {
                g.Key.ProductId,
                g.Key.ProductName,
                g.Key.ProductSku,
                TotalStockIn  = g.Where(t => t.Type == TransactionType.StockIn) .Sum(t => t.Quantity),
                TotalStockOut = g.Where(t => t.Type == TransactionType.StockOut).Sum(t => t.Quantity),
                TotalMovement = g.Sum(t => t.Quantity),
                TransactionCount = g.Count()
            })
            .OrderByDescending(x => x.TotalMovement)
            .ThenBy(x => x.ProductName)
            .Take(query.TopN)
            .ToListAsync(cancellationToken);

        var result = data.Select(x => new GetTopMovingProductsResponse(
            x.ProductId,
            x.ProductName,
            x.ProductSku,
            x.TotalStockIn,
            x.TotalStockOut,
            x.TotalMovement,
            x.TransactionCount
        )).ToList();

        return result;
    }
}
