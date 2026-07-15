using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Dashboard.GetSummary;

/// <summary>
/// Handles <see cref="GetSummaryQuery"/>.
///
/// <para>
/// Issues five lightweight aggregate queries against the read-optimised
/// <c>AsNoTracking()</c> path. All queries respect the global soft-delete
/// filter so deleted records are excluded automatically. The handler does
/// not materialise any full entity — each query returns a single scalar.
/// </para>
///
/// <para>
/// <strong>Recommended for Redis caching</strong> — the summary counts
/// change on every StockIn / StockOut / Product-Create / Supplier-Create
/// event. A short TTL of 30–60 seconds is appropriate for a dashboard widget.
/// </para>
/// </summary>
public sealed class GetSummaryHandler : IQueryHandler<GetSummaryQuery, GetSummaryResponse>
{
    private readonly IApplicationDbContext _context;

    public GetSummaryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<GetSummaryResponse>> Handle(
        GetSummaryQuery   query,
        CancellationToken cancellationToken)
    {
        var totalProducts = await _context.Products
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var totalCategories = await _context.Categories
            .AsNoTracking()
            .CountAsync(cancellationToken);

        var totalSuppliers = await _context.Suppliers
            .AsNoTracking()
            .CountAsync(cancellationToken);

        // SumAsync returns 0 when the set is empty — safe to call unconditionally.
        var currentInventoryQuantity = await _context.Products
            .AsNoTracking()
            .SumAsync(p => p.CurrentStock, cancellationToken);

        var lowStockCount = await _context.Products
            .AsNoTracking()
            .CountAsync(p => p.CurrentStock <= p.LowStockThreshold, cancellationToken);

        return new GetSummaryResponse(
            totalProducts,
            totalCategories,
            totalSuppliers,
            currentInventoryQuantity,
            lowStockCount);
    }
}
