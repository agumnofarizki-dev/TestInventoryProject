namespace InventoryManagement.Application.Features.Supplier.Create;

/// <summary>
/// Payload returned by the Create Supplier use case on success.
/// </summary>
public sealed record CreateSupplierResponse(
    /// <summary>Auto-generated identifier of the new supplier.</summary>
    Guid Id
);
