using System.Globalization;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;

/// <summary>
/// Handles <see cref="GetInventoryMovementQuery"/>.
///
/// <para>
/// <strong>Strategy:</strong>
/// Date-range filtering is pushed to SQL via a <c>WHERE</c> clause so only
/// the relevant rows are transferred. Only the three narrow columns needed
/// for grouping — <c>TransactionDate</c>, <c>Type</c>, <c>Quantity</c> — are
/// projected. In-memory grouping by the requested period is then applied to
/// the small, already-filtered set.
/// </para>
///
/// <para>
/// This approach is correct and performant for typical dashboard date ranges
/// (last 30 days / last 12 months). For systems with millions of transactions,
/// consider a pre-aggregated materialized view or a background job that writes
/// summary rows to a dedicated table. Redis caching with a short TTL is the
/// recommended first optimisation step.
/// </para>
///
/// <para>
/// <strong>Recommended for Redis caching</strong> — invalidated on every
/// StockIn / StockOut / StockAdjustment event.
/// </para>
/// </summary>
public sealed class GetInventoryMovementHandler
    : IQueryHandler<GetInventoryMovementQuery, GetInventoryMovementResponse>
{
    private readonly IApplicationDbContext _context;

    public GetInventoryMovementHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<GetInventoryMovementResponse>> Handle(
        GetInventoryMovementQuery query,
        CancellationToken         cancellationToken)
    {
        // ── 1. Filter at SQL level ────────────────────────────────────────────
        // Project only the three columns required for aggregation to minimise
        // data transfer between the database and application server.
        var dateFrom = query.DateFrom.HasValue
            ? DateTime.SpecifyKind(query.DateFrom.Value, DateTimeKind.Utc)
            : (DateTime?)null;
        var dateTo = query.DateTo.HasValue
            ? DateTime.SpecifyKind(query.DateTo.Value, DateTimeKind.Utc)
            : (DateTime?)null;

        var transactions = await _context.InventoryTransactions
            .AsNoTracking()
            .Where(t => !dateFrom.HasValue || t.TransactionDate >= dateFrom.Value)
            .Where(t => !dateTo.HasValue   || t.TransactionDate <= dateTo.Value)
            .Select(t => new { t.TransactionDate, t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        // ── 2. Group in memory by the requested period granularity ───────────
        var period = query.Period.Trim();

        var groups = period.ToUpperInvariant() switch
        {
            "WEEKLY" => transactions
                .GroupBy(t =>
                    $"{ISOWeek.GetYear(t.TransactionDate):D4}-W{ISOWeek.GetWeekOfYear(t.TransactionDate):D2}")
                .OrderBy(g => g.Key),

            "MONTHLY" => transactions
                .GroupBy(t => t.TransactionDate.ToString("yyyy-MM"))
                .OrderBy(g => g.Key),

            _ => // "DAILY" (default)
                transactions
                    .GroupBy(t => t.TransactionDate.ToString("yyyy-MM-dd"))
                    .OrderBy(g => g.Key)
        };

        var dataPoints = groups.Select(g =>
        {
            var totalIn  = g.Where(t => t.Type == TransactionType.StockIn) .Sum(t => t.Quantity);
            var totalOut = g.Where(t => t.Type == TransactionType.StockOut).Sum(t => t.Quantity);

            return new InventoryMovementDataPoint(
                PeriodLabel:      g.Key,
                TotalStockIn:     totalIn,
                TotalStockOut:    totalOut,
                NetMovement:      totalIn - totalOut,
                TransactionCount: g.Count());
        }).ToList();

        return new GetInventoryMovementResponse(
            Period:     period,
            DateFrom:   query.DateFrom,
            DateTo:     query.DateTo,
            DataPoints: dataPoints);
    }
}
