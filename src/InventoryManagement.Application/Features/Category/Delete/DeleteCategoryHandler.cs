using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Category.Delete;

/// <summary>
/// Handles <see cref="DeleteCategoryCommand"/> — soft-deletes a category.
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
///     Verify no active products reference this category.
///     A category with active products cannot be soft-deleted because products
///     would reference an invisible category, breaking referential integrity
///     at the application level.
///   </item>
///   <item>Call <c>category.Delete()</c> and persist.</item>
/// </list>
/// </para>
/// </summary>
public sealed class DeleteCategoryHandler
    : ICommandHandler<DeleteCategoryCommand, DeleteCategoryResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;

    public DeleteCategoryHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
    }

    public async Task<Result<DeleteCategoryResponse>> Handle(
        DeleteCategoryCommand command,
        CancellationToken     cancellationToken)
    {
        // ── 1. Load — bypass the global soft-delete filter ────────────────────
        var category = await _context.Categories
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == command.Id, cancellationToken);

        if (category is null)
            return Error.NotFound(
                "Category.NotFound",
                $"Category '{command.Id}' was not found.");

        // ── 2. Guard against double-deletion ──────────────────────────────────
        if (category.IsDeleted)
            return Error.Conflict(
                "Category.AlreadyDeleted",
                $"Category '{command.Id}' has already been deleted.");

        // ── 3. Verify no active products reference this category ──────────────
        // Products query respects the global filter — only active (non-deleted)
        // products are counted, which is exactly the invariant we want to enforce.
        var hasActiveProducts = await _context.Products
            .AnyAsync(p => p.CategoryId == command.Id, cancellationToken);

        if (hasActiveProducts)
            return Error.Conflict(
                "Category.HasActiveProducts",
                $"Category '{command.Id}' cannot be deleted because it is referenced by active products.");

        // ── 4. Soft-delete ────────────────────────────────────────────────────
        category.Delete(_currentUser.UserId!.Value, _dateTime.UtcNow);

        await _context.SaveChangesAsync(cancellationToken);

        return new DeleteCategoryResponse(category.Id, "Category deleted successfully.");
    }
}
