namespace InventoryManagement.Application.Features.Supplier.Delete;

/// <summary>Payload returned by the Delete Supplier use case on success.</summary>
public sealed record DeleteSupplierResponse(
    Guid   Id,
    string Message
);
