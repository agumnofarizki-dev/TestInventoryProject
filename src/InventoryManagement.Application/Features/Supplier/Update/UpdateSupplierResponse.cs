namespace InventoryManagement.Application.Features.Supplier.Update;

/// <summary>Payload returned by the Update Supplier use case on success.</summary>
public sealed record UpdateSupplierResponse(
    Guid   Id,
    string Message
);
