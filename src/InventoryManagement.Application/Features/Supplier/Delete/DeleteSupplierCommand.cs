using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Supplier.Delete;

/// <summary>
/// MediatR command for the Delete Supplier use case.
/// Implements <see cref="IAuthorizedRequest"/> — only authenticated callers may delete.
/// </summary>
public sealed record DeleteSupplierCommand(Guid Id)
    : ICommand<DeleteSupplierResponse>, IAuthorizedRequest;
