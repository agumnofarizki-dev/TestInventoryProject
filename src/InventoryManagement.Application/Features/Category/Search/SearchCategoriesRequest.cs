namespace InventoryManagement.Application.Features.Category.Search;

/// <summary>HTTP input model for <c>GET /api/v1/categories/search</c>.</summary>
public sealed record SearchCategoriesRequest(
    string Keyword,
    int    PageNumber = 1,
    int    PageSize   = 20
);
