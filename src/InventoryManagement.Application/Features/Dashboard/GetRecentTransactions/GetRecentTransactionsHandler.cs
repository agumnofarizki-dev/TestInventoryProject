using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;

/// <summary>
/// Handles <see cref="GetRecentTransactionsQuery"/>.
///
/// <para>
/// Executes a paginated LEFT JOIN between <c>inventory_transactions</c> and
/// <c>users</c> to resolve the operator's full name alongside the transaction
/// details. A LEFT JOIN is used because the user record may have been
/// deactivated or the system may have seeded transactions without a corresponding
/// identity row (e.g. integration test environments).
/// </para>
///
/// <para>
/// The <c>TransactionType</c> enum is kept as a CLR value during the SQL
/// projection to avoid EF Core translation issues, then converted to a string
/// via <c>ToString()</c> on the in-memory materialised set.
/// </para>
/// </summary>
public sealed class GetRecentTransactionsHandler
    : IQueryHandler<GetRecentTransactionsQuery, PagedResult<GetRecentTransactionsResponse>>
{
    private readonly IApplicationDbContext _context;

    public GetRecentTransactionsHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<Result<PagedResult<GetRecentTransactionsResponse>>> Handle(
        GetRecentTransactionsQuery query,
        CancellationToken          cancellationToken)
    {
        var totalCount = await _context.InventoryTransactions
            .AsNoTracking()
            .CountAsync(cancellationToken);

        // LEFT JOIN with Users to resolve operator name.
        // Anonymous projection keeps all non-enum fields SQL-translatable.
        var rawItems = await (
            from t in _context.InventoryTransactions.AsNoTracking()
            join u in _context.Users.AsNoTracking() on t.CreatedBy equals u.Id into usersGroup
            from u in usersGroup.DefaultIfEmpty()
            orderby t.TransactionDate descending, t.Id descending
            select new
            {
                t.Id,
                t.ProductId,
                t.ProductName,
                t.ProductSku,
                t.Type,                    // TransactionType enum — converted to string after materialisation
                t.Quantity,
                t.StockBefore,
                t.StockAfter,
                t.ReferenceNumber,
                t.TransactionDate,
                t.CreatedBy,
                CreatedByName = u != null
                    ? u.FirstName + " " + u.LastName
                    : (string?)null
            })
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(x => new GetRecentTransactionsResponse
        {
            Id              = x.Id,
            ProductId       = x.ProductId,
            ProductName     = x.ProductName,
            ProductSku      = x.ProductSku,
            TransactionType = x.Type.ToString(),
            Quantity        = x.Quantity,
            StockBefore     = x.StockBefore,
            StockAfter      = x.StockAfter,
            ReferenceNumber = x.ReferenceNumber,
            TransactionDate = x.TransactionDate,
            CreatedBy       = x.CreatedBy,
            CreatedByName   = x.CreatedByName
        }).ToList();

        return PagedResult<GetRecentTransactionsResponse>.Create(
            items, totalCount, query.PageNumber, query.PageSize);
    }
}
