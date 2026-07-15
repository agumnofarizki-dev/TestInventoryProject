using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Supplier.Create;

/// <summary>
/// MediatR command for the Create Supplier use case.
/// Implements <see cref="ICommand{CreateSupplierResponse}"/> and
/// <see cref="IAuthorizedRequest"/> so the pipeline rejects unauthenticated callers.
/// </summary>
public sealed record CreateSupplierCommand(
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
) : ICommand<CreateSupplierResponse>, IAuthorizedRequest;
