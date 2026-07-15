using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Reports.GetProductReport;

/// <summary>
/// Handles <see cref="GetProductReportQuery"/>.
///
/// <para>
/// <strong>Strategy:</strong>
/// Applies all filters (search, category, supplier, status) as SQL <c>WHERE</c>
/// predicates, then joins with Categories and Suppliers via LEFT JOIN to fetch
/// display names. A minimal column projection limits data transferred from the
/// database. The <c>Status</c> enum is converted to string after materialisation.
/// </para>
///
/// <para>
/// <strong>Search:</strong>
/// The keyword is normalised to lower-case before querying so the database
/// receives a fully-resolved bind parameter rather than applying SQL functions
/// to the literal at plan time. The search is applied to both <c>Name</c> and
/// <c>Sku</c> columns with a case-insensitive <c>LIKE</c> pattern.
/// </para>
/// </summary>
public sealed class GetProductReportHandler
    : IQueryHandler<GetProductReportQuery, PagedResult<ProductReportResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetProductReportHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<PagedResult<ProductReportResponse>>> Handle(
        GetProductReportQuery query,
        CancellationToken     cancellationToken)
    {
        // Pre-parse optional filters so typed comparisons are used in SQL.
        var normalised = query.Search?.Trim().ToLowerInvariant();

        ProductStatus? statusFilter = null;
        if (query.Status is not null &&
            Enum.TryParse<ProductStatus>(query.Status, ignoreCase: true, out var status))
            statusFilter = status;

        // Build the product source.  When a search keyword is provided, push the
        // LIKE predicates into raw SQL via FromSqlInterpolated to bypass the EF
        // Core 8 limitation where HasConversion properties (Sku) cannot be used
        // in EF.Functions.Like arguments.  When there is no keyword the normal
        // DbSet (with its global soft-delete filter) is used unchanged.
        var productSource = normalised == null
            ? _context.Products.AsNoTracking()
            : _context.RawSearchProducts($"""
                SELECT * FROM products
                WHERE  is_deleted = false
                  AND (LOWER(name) LIKE {$"%{normalised}%"}
                   OR  LOWER(sku)  LIKE {$"%{normalised}%"})
                """);

        var baseQuery =
            from p in productSource
            where !query.CategoryId.HasValue || p.CategoryId == query.CategoryId.Value
            where !query.SupplierId.HasValue || p.SupplierId == query.SupplierId.Value
            where statusFilter == null       || p.Status     == statusFilter.Value
            join c in _context.Categories.AsNoTracking() on p.CategoryId equals c.Id into catGroup
            from c in catGroup.DefaultIfEmpty()
            join s in _context.Suppliers.AsNoTracking() on p.SupplierId equals s.Id into suppGroup
            from s in suppGroup.DefaultIfEmpty()
            orderby p.Name, p.Id
            select new
            {
                p.Id,
                Sku           = p.Sku.Value,
                p.Name,
                p.Description,
                CategoryName  = c != null ? c.Name : string.Empty,
                SupplierName  = s != null ? s.Name : (string?)null,
                Price         = p.Price.Amount,
                CostPrice     = p.CostPrice != null ? (decimal?)p.CostPrice.Amount : null,
                p.CurrentStock,
                p.LowStockThreshold,
                p.Status
            };

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var rawItems = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(x => new ProductReportResponse
        {
            Id                = x.Id,
            Sku               = x.Sku,
            Name              = x.Name,
            Description       = x.Description,
            CategoryName      = x.CategoryName,
            SupplierName      = x.SupplierName,
            Price             = x.Price,
            CostPrice         = x.CostPrice,
            CurrentStock      = x.CurrentStock,
            LowStockThreshold = x.LowStockThreshold,
            Status            = x.Status.ToString()
        }).ToList();

        return PagedResult<ProductReportResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
