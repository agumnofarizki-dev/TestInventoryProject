using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Reports.GetLowStockReport;

/// <summary>
/// Handles <see cref="GetLowStockReportQuery"/>.
///
/// <para>
/// Filters products where <c>CurrentStock &lt;= LowStockThreshold</c> and
/// joins with Categories and Suppliers via LEFT JOIN to resolve display names.
/// Optional <c>CategoryId</c> and <c>SupplierId</c> filters are applied as
/// SQL <c>WHERE</c> predicates before the join so only matching rows are
/// transferred. <c>StockDeficit</c> is computed in C# after materialisation.
/// </para>
/// </summary>
public sealed class GetLowStockReportHandler
    : IQueryHandler<GetLowStockReportQuery, PagedResult<LowStockReportResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetLowStockReportHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<PagedResult<LowStockReportResponse>>> Handle(
        GetLowStockReportQuery query,
        CancellationToken      cancellationToken)
    {
        var baseQuery =
            from p in _context.Products.AsNoTracking()
            where p.CurrentStock <= p.LowStockThreshold
            where !query.CategoryId.HasValue || p.CategoryId == query.CategoryId.Value
            where !query.SupplierId.HasValue || p.SupplierId == query.SupplierId.Value
            join c in _context.Categories.AsNoTracking() on p.CategoryId equals c.Id into catGroup
            from c in catGroup.DefaultIfEmpty()
            join s in _context.Suppliers.AsNoTracking() on p.SupplierId equals s.Id into suppGroup
            from s in suppGroup.DefaultIfEmpty()
            orderby p.CurrentStock ascending, p.Name ascending
            select new
            {
                p.Id,
                Sku               = p.Sku.Value,
                p.Name,
                CategoryName      = c != null ? c.Name : string.Empty,
                SupplierName      = s != null ? s.Name : (string?)null,
                p.CurrentStock,
                LowStockThreshold = p.LowStockThreshold
            };

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var rawItems = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(x => new LowStockReportResponse
        {
            ProductId         = x.Id,
            Sku               = x.Sku,
            ProductName       = x.Name,
            CategoryName      = x.CategoryName,
            SupplierName      = x.SupplierName,
            CurrentStock      = x.CurrentStock,
            LowStockThreshold = x.LowStockThreshold,
            StockDeficit      = x.LowStockThreshold - x.CurrentStock
        }).ToList();

        return PagedResult<LowStockReportResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
