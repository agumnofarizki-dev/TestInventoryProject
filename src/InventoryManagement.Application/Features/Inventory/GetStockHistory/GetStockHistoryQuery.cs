using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Inventory.GetStockHistory;

/// <summary>
/// MediatR query returning a paginated, date-descending list of inventory transactions.
/// All filter parameters are optional.
/// Does not implement IAuthorizedRequest — history is readable by any authenticated session.
/// </summary>
public sealed record GetStockHistoryQuery(
    Guid?     ProductId,
    string?   TransactionType,
    DateTime? DateFrom,
    DateTime? DateTo,
    int       PageNumber,
    int       PageSize
) : IQuery<PagedResult<GetStockHistoryResponse>>;
