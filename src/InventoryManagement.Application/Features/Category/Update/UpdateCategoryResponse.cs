namespace InventoryManagement.Application.Features.Category.Update;

/// <summary>Payload returned by the Update Category use case on success.</summary>
public sealed record UpdateCategoryResponse(
    Guid   Id,
    string Message
);
