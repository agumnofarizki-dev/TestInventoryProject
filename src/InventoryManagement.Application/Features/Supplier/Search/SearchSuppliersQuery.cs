using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Supplier.Search;

/// <summary>MediatR query for supplier keyword search.</summary>
public sealed record SearchSuppliersQuery(
    string Keyword,
    int    PageNumber,
    int    PageSize
) : IQuery<PagedResult<SearchSuppliersResponse>>;
