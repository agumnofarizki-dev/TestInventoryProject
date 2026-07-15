using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Category.GetCategories;

/// <summary>MediatR query returning a paginated, name-sorted list of active categories.</summary>
public sealed record GetCategoriesQuery(
    int PageNumber,
    int PageSize
) : IQuery<PagedResult<GetCategoriesResponse>>;
