namespace InventoryManagement.Application.Features.Supplier.Search;

/// <summary>HTTP input model for <c>GET /api/v1/suppliers/search</c>.</summary>
public sealed record SearchSuppliersRequest(
    string Keyword,
    int    PageNumber = 1,
    int    PageSize   = 20
);
