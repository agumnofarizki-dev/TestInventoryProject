namespace InventoryManagement.Application.Features.Category.Delete;

/// <summary>Payload returned by the Delete Category use case on success.</summary>
public sealed record DeleteCategoryResponse(
    Guid   Id,
    string Message
);
