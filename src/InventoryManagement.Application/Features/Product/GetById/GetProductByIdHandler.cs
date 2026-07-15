using AutoMapper;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Product.GetById;

/// <summary>
/// Handles <see cref="GetProductByIdQuery"/> and returns
/// <c>Result&lt;GetProductByIdResponse&gt;</c>.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>
///     Load the product from the database using <c>AsNoTracking()</c> and eagerly
///     include its <c>Images</c> collection so the mapping has all data available.
///   </item>
///   <item>
///     Return <c>Error.NotFound</c> when no product matches the requested Id.
///   </item>
///   <item>
///     Map the loaded aggregate to <see cref="GetProductByIdResponse"/> via
///     AutoMapper (value-object unwrapping, computed <c>IsLowStock</c>, and
///     image ordering are handled in <c>ProductProfile</c>).
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Why <c>AsNoTracking()</c>:</strong>
/// This handler is a pure read operation and will never call
/// <c>SaveChangesAsync()</c>.  Skipping EF Core's change-tracking mechanism
/// avoids allocating snapshot objects for the entity and its related images,
/// which reduces memory pressure and measurably improves throughput on
/// high-frequency read paths.
/// </para>
///
/// <para>
/// <strong>Why <c>Include(p =&gt; p.Images)</c>:</strong>
/// <c>GetProductByIdResponse</c> exposes the full ordered image collection.
/// Without the <c>Include</c>, EF Core would leave the navigation property
/// unloaded (lazy-loading is not enabled), and AutoMapper would produce an
/// empty list even when images exist.
/// </para>
/// </summary>
public sealed class GetProductByIdHandler
    : IQueryHandler<GetProductByIdQuery, GetProductByIdResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly IMapper               _mapper;

    public GetProductByIdHandler(IApplicationDbContext context, IMapper mapper)
    {
        _context = context;
        _mapper  = mapper;
    }

    public async Task<Result<GetProductByIdResponse>> Handle(
        GetProductByIdQuery query,
        CancellationToken   cancellationToken)
    {
        // AsNoTracking() — read-only path; no change tracking overhead needed.
        var product = await _context.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == query.Id, cancellationToken);

        if (product is null)
            return Error.NotFound(
                "Product.NotFound",
                $"Product '{query.Id}' was not found.");

        return _mapper.Map<GetProductByIdResponse>(product);
    }
}
