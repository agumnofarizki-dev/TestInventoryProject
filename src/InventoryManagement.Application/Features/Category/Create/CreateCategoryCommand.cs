using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Category.Create;

/// <summary>
/// MediatR command for the Create Category use case.
/// Implements <see cref="ICommand{CreateCategoryResponse}"/> and
/// <see cref="IAuthorizedRequest"/> so the pipeline rejects unauthenticated callers.
/// </summary>
public sealed record CreateCategoryCommand(
    string  Name,
    string? Description
) : ICommand<CreateCategoryResponse>, IAuthorizedRequest;
