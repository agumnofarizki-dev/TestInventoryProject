using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Supplier.GetSuppliers;

/// <summary>MediatR query returning a paginated, name-sorted list of active suppliers.</summary>
public sealed record GetSuppliersQuery(
    int PageNumber,
    int PageSize
) : IQuery<PagedResult<GetSuppliersResponse>>;
