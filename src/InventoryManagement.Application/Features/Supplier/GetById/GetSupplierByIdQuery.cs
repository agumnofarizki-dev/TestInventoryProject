using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Supplier.GetById;

/// <summary>MediatR query that fetches a single supplier by its unique identifier.</summary>
public sealed record GetSupplierByIdQuery(Guid Id) : IQuery<GetSupplierByIdResponse>;
