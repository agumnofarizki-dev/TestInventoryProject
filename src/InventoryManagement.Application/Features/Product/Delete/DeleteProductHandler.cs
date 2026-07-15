using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Product.Delete;

/// <summary>
/// Handles <see cref="DeleteProductCommand"/> and returns
/// <see cref="Result{DeleteProductResponse}"/> on success.
///
/// <para>
/// <strong>Orchestration steps:</strong>
/// <list type="number">
///   <item>
///     Load the product using <c>IgnoreQueryFilters()</c> so that rows hidden
///     by the global soft-delete filter (<c>HasQueryFilter(p =&gt; !p.IsDeleted)</c>)
///     are still reachable.  This allows the handler to distinguish between
///     two different failure states:
///     <list type="bullet">
///       <item><c>null</c>              → the record was never created → <c>Error.NotFound</c>.</item>
///       <item><c>IsDeleted == true</c> → the record was deleted previously → <c>Error.Conflict</c>.</item>
///     </list>
///     Without <c>IgnoreQueryFilters()</c>, a previously soft-deleted product
///     would be indistinguishable from one that never existed, and the handler
///     could not return the specific "already deleted" error required by the
///     business rule.
///   </item>
///   <item>
///     Guard against double-deletion: if <c>IsDeleted == true</c>, return
///     <c>Error.Conflict</c> rather than silently succeeding.  Double-deletion
///     indicates a client bug (e.g. duplicate request, stale UI state) and should
///     be surfaced, not hidden.
///   </item>
///   <item>
///     Call <c>product.Delete(deletedBy, timestamp)</c>.  This domain method sets
///     <c>IsDeleted = true</c>, <c>DeletedAt</c>, <c>DeletedBy</c>, and calls
///     <c>SetUpdatedAudit()</c> — keeping the last-modified trail accurate.
///   </item>
///   <item>
///     Persist via <c>IApplicationDbContext.SaveChangesAsync()</c>.  EF Core
///     tracks the <c>IsDeleted</c> mutation as a standard property change, so no
///     special interceptor participation is required when calling <c>Delete()</c>
///     on the domain entity directly.
///   </item>
///   <item>Return <see cref="DeleteProductResponse"/> with the product id and a confirmation message.</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>No domain events dispatched:</strong>
/// <c>product.Delete()</c> raises <c>ProductDeletedEvent</c> internally and queues it
/// on the aggregate.  Publishing is intentionally deferred until the
/// <c>IDomainEventDispatcher</c> infrastructure is in place.  When that is wired,
/// downstream handlers (cache invalidation, audit log, search-index removal)
/// will receive the event automatically with no changes to this handler.
/// </para>
///
/// <para>
/// <strong>Physical deletion is never performed.</strong>
/// This handler only calls <c>SoftDeleteEntity.Delete()</c> — the row remains in
/// the database with <c>is_deleted = true</c>.  Hard-deleting data requires a
/// separate, privileged data-retention operation that is outside the scope of the
/// public API.
/// </para>
///
/// <para>
/// <strong>Audit fields:</strong>
/// <c>DeletedBy</c> and <c>UpdatedBy</c> are both set to the authenticated user's
/// id sourced from <see cref="ICurrentUser"/>.  <c>DeletedAt</c> and <c>UpdatedAt</c>
/// are set to the UTC timestamp sourced from <see cref="IDateTime"/>.  Neither
/// value is accepted from the client.
/// </para>
/// </summary>
public sealed class DeleteProductHandler
    : ICommandHandler<DeleteProductCommand, DeleteProductResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;
    private readonly ICacheService         _cache;

    public DeleteProductHandler(
        IApplicationDbContext context,
        ICurrentUser          currentUser,
        IDateTime             dateTime,
        ICacheService         cache)
    {
        _context     = context;
        _currentUser = currentUser;
        _dateTime    = dateTime;
        _cache       = cache;
    }

    public async Task<Result<DeleteProductResponse>> Handle(
        DeleteProductCommand command,
        CancellationToken    cancellationToken)
    {
        // ── 1. Load product — bypass the global soft-delete query filter ───────
        // IgnoreQueryFilters() is required so that already-deleted products are
        // still reachable.  Without it, a soft-deleted product would return null
        // and be misreported as "not found" instead of "already deleted".
        var product = await _context.Products
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);

        if (product is null)
            return Error.NotFound(
                "Product.NotFound",
                $"Product '{command.Id}' was not found.");

        // ── 2. Guard against double-deletion ──────────────────────────────────
        // Returning Conflict rather than silently succeeding surfaces client bugs
        // (duplicate requests, stale UI) and preserves the integrity of the audit
        // trail — a second deletion record would misrepresent who last acted on it.
        if (product.IsDeleted)
            return Error.Conflict(
                "Product.AlreadyDeleted",
                $"Product '{command.Id}' has already been deleted.");

        // ── 3. Resolve audit context ──────────────────────────────────────────
        // ICurrentUser.UserId is non-null here: IAuthorizedRequest + AuthorizationBehavior
        // guarantee an authenticated user before the handler executes.
        var deletedBy = _currentUser.UserId!.Value;
        var timestamp = _dateTime.UtcNow;

        // ── 4. Apply soft delete via domain method ────────────────────────────
        // SoftDeleteEntity.Delete() sets IsDeleted = true, DeletedAt, DeletedBy,
        // and calls SetUpdatedAudit() so UpdatedAt / UpdatedBy stay accurate.
        product.Delete(deletedBy, timestamp);

        // ── 5. Persist ────────────────────────────────────────────────────────
        await _context.SaveChangesAsync(cancellationToken);

        // ── 6. Invalidate caches ──────────────────────────────────────────────
        await ProductCacheKeys.InvalidateProductAsync(_cache, command.Id, cancellationToken);

        return new DeleteProductResponse(
            product.Id,
            "Product deleted successfully.");
    }
}
