using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Reports.GetStockBalanceReport;

/// <summary>
/// Handles <see cref="GetStockBalanceReportQuery"/>.
///
/// <para>
/// <strong>Strategy:</strong>
/// Projects Products with LEFT JOINs to Categories and Suppliers so that
/// category and supplier names are fetched in a single SQL statement.
/// <c>AsNoTracking()</c> is applied to all three sets. Only the columns
/// required for <see cref="StockBalanceReportResponse"/> are transferred.
/// The <c>StockStatus</c> label is computed in C# after materialisation
/// to avoid non-translatable conditional expressions in SQL.
/// </para>
/// </summary>
public sealed class GetStockBalanceReportHandler
    : IQueryHandler<GetStockBalanceReportQuery, PagedResult<StockBalanceReportResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetStockBalanceReportHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<PagedResult<StockBalanceReportResponse>>> Handle(
        GetStockBalanceReportQuery query,
        CancellationToken          cancellationToken)
    {
        // Build base query with LEFT JOINs to resolve category and supplier names.
        // Global soft-delete filters on Products, Categories, and Suppliers are
        // applied automatically — deleted entities are excluded without explicit WHERE.
        var baseQuery =
            from p in _context.Products.AsNoTracking()
            join c in _context.Categories.AsNoTracking() on p.CategoryId equals c.Id into catGroup
            from c in catGroup.DefaultIfEmpty()
            join s in _context.Suppliers.AsNoTracking() on p.SupplierId equals s.Id into suppGroup
            from s in suppGroup.DefaultIfEmpty()
            orderby p.Name, p.Id
            select new
            {
                p.Id,
                Sku          = p.Sku.Value,
                p.Name,
                CategoryName = c != null ? c.Name : string.Empty,
                SupplierName = s != null ? s.Name : (string?)null,
                p.CurrentStock,
                MinimumStock = p.LowStockThreshold
            };

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var rawItems = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(x => new StockBalanceReportResponse
        {
            ProductId    = x.Id,
            Sku          = x.Sku,
            ProductName  = x.Name,
            CategoryName = x.CategoryName,
            SupplierName = x.SupplierName,
            CurrentStock = x.CurrentStock,
            MinimumStock = x.MinimumStock,
            StockStatus  = ComputeStockStatus(x.CurrentStock, x.MinimumStock)
        }).ToList();

        return PagedResult<StockBalanceReportResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }

    private static string ComputeStockStatus(int currentStock, int minimumStock) =>
        currentStock == 0        ? "Out of Stock" :
        currentStock <= minimumStock ? "Low Stock"    :
                                   "In Stock";
}
