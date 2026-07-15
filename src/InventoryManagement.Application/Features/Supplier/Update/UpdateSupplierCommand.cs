using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Supplier.Update;

/// <summary>
/// MediatR command for the Update Supplier use case.
/// Implements <see cref="IAuthorizedRequest"/> — only authenticated callers may update suppliers.
/// </summary>
public sealed record UpdateSupplierCommand(
    Guid    Id,
    string  Name,
    string  Email,
    string? Phone,
    string? AddressStreet,
    string? AddressCity,
    string? AddressState,
    string? AddressPostalCode,
    string? AddressCountry,
    string? ContactPerson,
    string? Notes
) : ICommand<UpdateSupplierResponse>, IAuthorizedRequest;
