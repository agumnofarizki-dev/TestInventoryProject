using AutoMapper;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Supplier.GetById;

/// <summary>
/// Handles <see cref="GetSupplierByIdQuery"/>.
/// Returns <c>Error.NotFound</c> when the supplier does not exist or is soft-deleted.
/// </summary>
public sealed class GetSupplierByIdHandler
    : IQueryHandler<GetSupplierByIdQuery, GetSupplierByIdResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetSupplierByIdHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<GetSupplierByIdResponse>> Handle(
        GetSupplierByIdQuery query,
        CancellationToken    cancellationToken)
    {
        var supplier = await _context.Suppliers
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == query.Id, cancellationToken);

        if (supplier is null)
            return Error.NotFound(
                "Supplier.NotFound",
                $"Supplier '{query.Id}' was not found.");

        return _mapper.Map<GetSupplierByIdResponse>(supplier);
    }
}
