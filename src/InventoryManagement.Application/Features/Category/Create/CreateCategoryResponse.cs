namespace InventoryManagement.Application.Features.Category.Create;

/// <summary>
/// Payload returned by the Create Category use case on success.
/// </summary>
public sealed record CreateCategoryResponse(
    /// <summary>Auto-generated identifier of the new category.</summary>
    Guid Id
);
