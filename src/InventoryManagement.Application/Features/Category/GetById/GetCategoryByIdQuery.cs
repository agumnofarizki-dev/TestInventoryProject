using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Category.GetById;

/// <summary>MediatR query that fetches a single category by its unique identifier.</summary>
public sealed record GetCategoryByIdQuery(Guid Id) : IQuery<GetCategoryByIdResponse>;
