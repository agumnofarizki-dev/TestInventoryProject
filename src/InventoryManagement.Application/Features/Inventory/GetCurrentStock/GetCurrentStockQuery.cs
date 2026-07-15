using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Inventory.GetCurrentStock;

/// <summary>
/// MediatR query returning a paginated list of products with their current stock levels.
/// Does not implement IAuthorizedRequest — stock levels are readable by any authenticated session.
/// </summary>
public sealed record GetCurrentStockQuery(
    int PageNumber,
    int PageSize
) : IQuery<PagedResult<GetCurrentStockResponse>>;
