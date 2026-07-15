using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Reports.GetSupplierReport;

/// <summary>
/// Handles <see cref="GetSupplierReportQuery"/>.
///
/// <para>
/// <strong>Strategy:</strong>
/// Issues two queries to avoid an N+1 pattern:
/// <list type="number">
///   <item>
///     A <c>GROUP BY</c> aggregate on Products to compute the active product
///     count per supplier in a single SQL round-trip.
///   </item>
///   <item>
///     A simple <c>SELECT</c> on Suppliers for the supplier master data.
///   </item>
/// </list>
/// Both queries are <c>AsNoTracking()</c>. The two result sets are joined
/// in C# via dictionary lookup — O(1) per supplier row.
/// </para>
/// </summary>
public sealed class GetSupplierReportHandler
    : IQueryHandler<GetSupplierReportQuery, IReadOnlyList<SupplierReportResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetSupplierReportHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<IReadOnlyList<SupplierReportResponse>>> Handle(
        GetSupplierReportQuery query,
        CancellationToken      cancellationToken)
    {
        // ── 1. Aggregate active product counts per supplier ───────────────────
        // Products global soft-delete filter already excludes deleted products.
        var productCounts = await _context.Products
            .AsNoTracking()
            .Where(p => p.SupplierId.HasValue && p.Status == ProductStatus.Active)
            .GroupBy(p => p.SupplierId!.Value)
            .Select(g => new { SupplierId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SupplierId, x => x.Count, cancellationToken);

        // ── 2. Fetch supplier master data ─────────────────────────────────────
        // Suppliers global soft-delete filter already excludes deleted suppliers.
        var suppliers = await _context.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ThenBy(s => s.Id)
            .ToListAsync(cancellationToken);

        // ── 3. Join in memory (O(1) dictionary lookup per row) ────────────────
        var result = suppliers.Select(s => new SupplierReportResponse
        {
            Id                  = s.Id,
            Name                = s.Name,
            Email               = s.Email.Value,
            Phone               = s.Phone?.Value,
            ContactPerson       = s.ContactPerson,
            ActiveProductsCount = productCounts.GetValueOrDefault(s.Id, 0),
            Status              = "Active"
        }).ToList();

        return result;
    }
}
