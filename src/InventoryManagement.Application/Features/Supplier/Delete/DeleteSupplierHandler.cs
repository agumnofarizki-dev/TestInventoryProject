using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Supplier.Delete;

/// <summary>
/// Handles <see cref="DeleteSupplierCommand"/> — soft-deletes a supplier.
///
/// <para>
/// <strong>Steps:</strong>
/// <list type="number">
///   <item>
///     Load with <c>IgnoreQueryFilters()</c> to distinguish
///     "never existed" (→ <c>Error.NotFound</c>) from
///     "already deleted" (→ <c>Error.Conflict</c>).
///   </item>
///   <item>Guard against double-deletion.</item>
///   <item>
///     Verify no active products reference this supplier.
///     A supplier with active products cannot be soft-deleted because products
///     would reference an invisible supplier, breaking referential integrity
///     at the application level.
///   </item>
///   <item>Call <c>supplier.Delete()</c> and persist.</item>
/// </list>
/// </para>
/// </summary>
public sealed class DeleteSupplierHandler
    : ICommandHandler<DeleteSupplierCommand, DeleteSupplierResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public DeleteSupplierHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<DeleteSupplierResponse>> Handle(
        DeleteSupplierCommand command,
        CancellationToken     cancellationToken)
    {
        // ── 1. Load — bypass the global soft-delete filter ────────────────────
        var supplier = await _context.Suppliers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == command.Id, cancellationToken);

        if (supplier is null)
            return Error.NotFound(
                "Supplier.NotFound",
                $"Supplier '{command.Id}' was not found.");

        // ── 2. Guard against double-deletion ──────────────────────────────────
        if (supplier.IsDeleted)
            return Error.Conflict(
                "Supplier.AlreadyDeleted",
                $"Supplier '{command.Id}' has already been deleted.");

        // ── 3. Verify no active products reference this supplier ──────────────
        // Products query respects the global filter — only active (non-deleted)
        // products are counted, which is exactly the invariant we want to enforce.
        var hasActiveProducts = await _context.Products
            .AnyAsync(p => p.SupplierId == command.Id, cancellationToken);

        if (hasActiveProducts)
            return Error.Conflict(
                "Supplier.HasActiveProducts",
                $"Supplier '{command.Id}' cannot be deleted because it is referenced by active products.");

        // ── 4. Soft-delete ────────────────────────────────────────────────────
        supplier.Delete(_currentUser.UserId!.Value, _dateTime.UtcNow);

        await _context.SaveChangesAsync(cancellationToken);

        return new DeleteSupplierResponse(supplier.Id, "Supplier deleted successfully.");
    }
}
