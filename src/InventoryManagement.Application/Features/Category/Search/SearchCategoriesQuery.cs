using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Category.Search;

/// <summary>MediatR query for category keyword search.</summary>
public sealed record SearchCategoriesQuery(
    string Keyword,
    int    PageNumber,
    int    PageSize
) : IQuery<PagedResult<SearchCategoriesResponse>>;
