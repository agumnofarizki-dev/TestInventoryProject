using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;

/// <summary>
/// MediatR query returning a paginated, date-descending list of inventory transactions
/// for the "Recent Activity" dashboard widget.
/// </summary>
public sealed record GetRecentTransactionsQuery(
    int PageNumber,
    int PageSize
) : IQuery<PagedResult<GetRecentTransactionsResponse>>;
