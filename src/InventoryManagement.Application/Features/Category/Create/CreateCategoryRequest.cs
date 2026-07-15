namespace InventoryManagement.Application.Features.Category.Create;

/// <summary>
/// HTTP input model for <c>POST /api/v1/categories</c>.
/// Bound from the request body by the controller.
/// </summary>
public sealed record CreateCategoryRequest(
    /// <summary>Display name. Required. Max 100 characters. Must be unique among active categories.</summary>
    string Name,

    /// <summary>Optional long description. Max 1 000 characters. Pass <c>null</c> to omit.</summary>
    string? Description
);
