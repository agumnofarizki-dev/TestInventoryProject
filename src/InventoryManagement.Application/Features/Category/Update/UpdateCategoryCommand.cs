using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Category.Update;

/// <summary>
/// MediatR command for the Update Category use case.
/// Implements <see cref="IAuthorizedRequest"/> — only authenticated callers may update categories.
/// </summary>
public sealed record UpdateCategoryCommand(
    Guid    Id,
    string  Name,
    string? Description
) : ICommand<UpdateCategoryResponse>, IAuthorizedRequest;
