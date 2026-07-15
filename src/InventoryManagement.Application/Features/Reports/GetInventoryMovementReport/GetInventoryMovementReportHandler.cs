using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;

/// <summary>
/// Handles <see cref="GetInventoryMovementReportQuery"/>.
///
/// <para>
/// <strong>Strategy:</strong> All filter criteria (date range, product, supplier,
/// transaction type) are pushed to the database as SQL <c>WHERE</c> predicates.
/// Only the minimal columns required for aggregation are projected.
/// In-memory grouping and opening/closing stock derivation are performed on
/// the already-filtered, small materialised set.
/// </para>
///
/// <para>
/// Opening stock = <c>StockBefore</c> of the earliest transaction in the range.
/// Closing stock = <c>StockAfter</c> of the latest transaction in the range.
/// </para>
/// </summary>
public sealed class GetInventoryMovementReportHandler
    : IQueryHandler<GetInventoryMovementReportQuery, IReadOnlyList<InventoryMovementReportResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetInventoryMovementReportHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<IReadOnlyList<InventoryMovementReportResponse>>> Handle(
        GetInventoryMovementReportQuery query,
        CancellationToken               cancellationToken)
    {
        // Pre-parse the optional TransactionType string into the domain enum so
        // the WHERE clause uses a typed comparison (no string conversion at query time).
        TransactionType? typeFilter = query.TransactionType?.ToUpperInvariant() switch
        {
            "STOCKIN"  => TransactionType.StockIn,
            "STOCKOUT" => TransactionType.StockOut,
            _          => null
        };

        var dateFrom = query.DateFrom.HasValue
            ? DateTime.SpecifyKind(query.DateFrom.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var dateTo = query.DateTo.HasValue
            ? DateTime.SpecifyKind(query.DateTo.Value, DateTimeKind.Utc)
            : (DateTime?)null;

        // Filter at SQL level — project only columns required for aggregation.
        var rawData = await _context.InventoryTransactions
            .AsNoTracking()
            .Where(t => !query.ProductId.HasValue  || t.ProductId  == query.ProductId.Value)
            .Where(t => !query.SupplierId.HasValue || t.SupplierId == query.SupplierId.Value)
            .Where(t => !dateFrom.HasValue         || t.TransactionDate >= dateFrom.Value)
            .Where(t => !dateTo.HasValue           || t.TransactionDate <= dateTo.Value)
            .Where(t => typeFilter == null         || t.Type == typeFilter.Value)
            .Select(t => new
            {
                t.ProductId,
                t.ProductSku,
                t.ProductName,
                t.Type,
                t.Quantity,
                t.StockBefore,
                t.StockAfter,
                t.TransactionDate
            })
            .ToListAsync(cancellationToken);

        if (rawData.Count == 0)
            return Array.Empty<InventoryMovementReportResponse>();

        // Aggregate in memory — group by product identity.
        var result = rawData
            .GroupBy(t => new { t.ProductId, t.ProductSku, t.ProductName })
            .Select(g =>
            {
                var ordered      = g.OrderBy(t => t.TransactionDate).ToList();
                var openingStock = ordered[0].StockBefore;
                var closingStock = ordered[^1].StockAfter;
                var quantityIn   = g.Where(t => t.Type == TransactionType.StockIn)
                                    .Sum(t => t.Quantity);
                var quantityOut  = g.Where(t => t.Type == TransactionType.StockOut)
                                    .Sum(t => t.Quantity);

                return new InventoryMovementReportResponse(
                    g.Key.ProductId,
                    g.Key.ProductSku,
                    g.Key.ProductName,
                    openingStock,
                    quantityIn,
                    quantityOut,
                    Adjustment: 0,
                    closingStock);
            })
            .OrderBy(r => r.ProductName)
            .ToList();

        return result;
    }
}
