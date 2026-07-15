namespace InventoryManagement.Application.Features.Category.Update;

/// <summary>HTTP input model for <c>PUT /api/v1/categories/{id}</c>.</summary>
public sealed record UpdateCategoryRequest(
    /// <summary>New display name. Required. Max 100 characters. Must be unique among active categories.</summary>
    string Name,

    /// <summary>New description. Pass <c>null</c> to clear. Max 1 000 characters when provided.</summary>
    string? Description
);
