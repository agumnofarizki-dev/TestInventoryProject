using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Category.Delete;

/// <summary>
/// MediatR command for the Delete Category use case.
/// Implements <see cref="IAuthorizedRequest"/> — only authenticated callers may delete.
/// </summary>
public sealed record DeleteCategoryCommand(Guid Id)
    : ICommand<DeleteCategoryResponse>, IAuthorizedRequest;
