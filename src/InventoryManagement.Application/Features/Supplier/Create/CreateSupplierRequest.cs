namespace InventoryManagement.Application.Features.Supplier.Create;

/// <summary>
/// HTTP input model for <c>POST /api/v1/suppliers</c>.
/// Bound from the request body by the controller.
/// </summary>
public sealed record CreateSupplierRequest(
    /// <summary>Supplier display name. Required. Max 200 characters. Must be unique among active suppliers.</summary>
    string Name,

    /// <summary>Contact email address. Required. Must be a valid email.</summary>
    string Email,

    /// <summary>Phone number in E.164 format (e.g. +628123456789). Optional.</summary>
    string? Phone,

    /// <summary>Street address component. Required when address is provided.</summary>
    string? AddressStreet,

    /// <summary>City. Optional.</summary>
    string? AddressCity,

    /// <summary>State or province. Optional.</summary>
    string? AddressState,

    /// <summary>Postal / ZIP code. Optional.</summary>
    string? AddressPostalCode,

    /// <summary>Country. Optional.</summary>
    string? AddressCountry,

    /// <summary>Name of the contact person at this supplier. Optional. Max 255 characters.</summary>
    string? ContactPerson,

    /// <summary>Free-form notes. Optional.</summary>
    string? Notes
);
