namespace InventoryManagement.Application.Features.Supplier.Update;

/// <summary>HTTP input model for <c>PUT /api/v1/suppliers/{id}</c>.</summary>
public sealed record UpdateSupplierRequest(
    /// <summary>New display name. Required. Max 200 characters. Must be unique among active suppliers.</summary>
    string Name,

    /// <summary>New email address. Required. Must be valid.</summary>
    string Email,

    /// <summary>Phone in E.164 format. Pass <c>null</c> to clear. Must not be empty when provided.</summary>
    string? Phone,

    /// <summary>Street address. Required when an address is present. Pass <c>null</c> to clear the entire address.</summary>
    string? AddressStreet,

    /// <summary>City. Optional.</summary>
    string? AddressCity,

    /// <summary>State or province. Optional.</summary>
    string? AddressState,

    /// <summary>Postal / ZIP code. Optional.</summary>
    string? AddressPostalCode,

    /// <summary>Country. Optional.</summary>
    string? AddressCountry,

    /// <summary>Contact person name. Pass <c>null</c> to clear. Max 255 characters.</summary>
    string? ContactPerson,

    /// <summary>Free-form notes. Pass <c>null</c> to clear.</summary>
    string? Notes
);
