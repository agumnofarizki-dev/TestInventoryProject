using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Interfaces;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace InventoryManagement.Application.Features.Product.Update;

/// <summary>
/// Handles <see cref="UpdateProductCommand"/> and returns
/// <see cref="Result{UpdateProductResponse}"/> on success.
///
/// <para>
/// <strong>Orchestration steps:</strong>
/// <list type="number">
///   <item>Load the target product — return <c>Error.NotFound</c> when absent.</item>
///   <item>
///     Verify the submitted SKU matches the stored SKU.  SKU is immutable after
///     creation; any attempt to change it returns <c>Error.Conflict</c> before
///     the remaining checks run.
///   </item>
///   <item>
///     Verify barcode uniqueness: if a barcode is provided and differs from the
///     product's current barcode, check no other active product carries it.
///   </item>
///   <item>Verify the referenced <c>Category</c> exists.</item>
///   <item>Verify the referenced <c>Supplier</c> exists when provided.</item>
///   <item>
///     Construct value objects (<see cref="Money"/>, <see cref="Barcode"/>)
///     and parse <see cref="ProductStatus"/> from the validated strings.
///   </item>
///   <item>Call <c>product.Update(...)</c> to mutate all scalar fields.</item>
///   <item>
///     Call <c>product.ChangeStatus(...)</c> when the requested status differs
///     from the current one — this is a separate domain method per the aggregate
///     design.
///   </item>
///   <item>
///     Persist changes via <c>IApplicationDbContext.SaveChangesAsync()</c> and
///     return <see cref="UpdateProductResponse"/>.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Why business validation belongs in the handler and not the validator:</strong>
/// The <see cref="UpdateProductValidator"/> fires before any I/O and rejects
/// malformed input (empty fields, out-of-range numbers, bad format strings).
/// Business rules — product existence, referential integrity of Category and
/// Supplier, SKU/barcode uniqueness — require database reads.  Placing them in
/// the validator would break the single-responsibility principle (the validator
/// would need a <c>DbContext</c>) and would execute an extra database round-trip
/// even before model validation succeeds.  The handler is the correct home for
/// all checks that require I/O.
/// </para>
///
/// <para>
/// <strong>Domain events:</strong>
/// <c>Product.Update()</c> and <c>Product.ChangeStatus()</c> raise domain events
/// internally (<c>ProductUpdatedEvent</c>).  Publishing is intentionally deferred
/// until the event-dispatcher infrastructure is in place; the events are queued
/// on the aggregate and will be flushed then.
/// </para>
///
/// <para>
/// <strong>Audit fields:</strong>
/// <c>UpdatedAt</c> and <c>UpdatedBy</c> are set by <c>product.Update()</c> via
/// <c>AuditableEntity.SetUpdatedAudit(updatedBy, timestamp)</c>.  The handler
/// supplies the authenticated user's id from <see cref="ICurrentUser"/> and
/// the current UTC time from <see cref="IDateTime"/>.  Neither field is
/// accepted from the client — the client is never trusted to set its own
/// audit trail.
/// </para>
/// </summary>
public sealed class UpdateProductHandler
    : ICommandHandler<UpdateProductCommand, UpdateProductResponse>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUser          _currentUser;
    private readonly IDateTime             _dateTime;
    private readonly ICacheService         _cache;

    public UpdateProductHandler(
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

    public async Task<Result<UpdateProductResponse>> Handle(
        UpdateProductCommand command,
        CancellationToken    cancellationToken)
    {
        // ── 1. Load product (must exist) ──────────────────────────────────────
        var product = await _context.Products
            .FirstOrDefaultAsync(p => p.Id == command.Id, cancellationToken);

        if (product is null)
            return Error.NotFound(
                "Product.NotFound",
                $"Product '{command.Id}' was not found.");

        // ── 2. SKU immutability check ─────────────────────────────────────────
        // SKU normalisation mirrors Sku.Of() which uppercases on creation.
        // Comparing the normalised submitted value against the stored value
        // ensures "widget-001" vs "WIDGET-001" are treated identically.
        var normalisedSku = command.Sku.Trim().ToUpperInvariant();

        if (product.Sku.Value != normalisedSku)
            return Error.Conflict(
                "Product.SkuImmutable",
                $"SKU cannot be changed after creation. " +
                $"Expected '{product.Sku.Value}', received '{normalisedSku}'.");

        // ── 3. Barcode uniqueness (only when barcode is new or changed) ────────
        // Skip the query entirely when:
        //   a) No barcode is submitted (null → clear the barcode).
        //   b) The submitted barcode is identical to the current one.
        // This avoids a wasted database round-trip in the common case.
        if (command.Barcode is not null)
        {
            var normalisedBarcode = command.Barcode.Trim();
            var barcodeChanged    = product.Barcode?.Value != normalisedBarcode;

            if (barcodeChanged)
            {
                var barcodeTaken = await _context.Products
                    .AnyAsync(
                        p => p.Id != command.Id
                          && p.Barcode != null
                          && p.Barcode.Value == normalisedBarcode,
                        cancellationToken);

                if (barcodeTaken)
                    return Error.Conflict(
                        "Product.DuplicateBarcode",
                        $"A product with barcode '{normalisedBarcode}' already exists.");
            }
        }

        // ── 4. Category must exist ────────────────────────────────────────────
        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == command.CategoryId, cancellationToken);

        if (!categoryExists)
            return Error.NotFound(
                "Category.NotFound",
                $"Category '{command.CategoryId}' was not found.");

        // ── 5. Supplier must exist when provided ──────────────────────────────
        if (command.SupplierId.HasValue)
        {
            var supplierExists = await _context.Suppliers
                .AnyAsync(s => s.Id == command.SupplierId.Value, cancellationToken);

            if (!supplierExists)
                return Error.NotFound(
                    "Supplier.NotFound",
                    $"Supplier '{command.SupplierId.Value}' was not found.");
        }

        // ── 6. Build value objects ────────────────────────────────────────────
        // Money.Of() enforces non-negative amounts and rounds to 2 d.p.
        // Barcode.Of() enforces bounded length.
        // Sku.Of() is not called — SKU is read from the existing product.
        // Enum.Parse is safe here: the validator has already confirmed the
        // Status string is one of the known enum names.
        var sellingPrice  = Money.Of(command.SellingPrice);
        var purchasePrice = command.PurchasePrice.HasValue
            ? Money.Of(command.PurchasePrice.Value)
            : (Money?)null;
        var barcode       = command.Barcode is not null
            ? Barcode.Of(command.Barcode.Trim())
            : (Barcode?)null;
        var newStatus     = Enum.Parse<ProductStatus>(command.Status);

        // ── 7. Resolve audit context ──────────────────────────────────────────
        // ICurrentUser.UserId is non-null here: IAuthorizedRequest + AuthorizationBehavior
        // guarantee an authenticated user before the handler executes.
        var updatedBy = _currentUser.UserId!.Value;
        var timestamp = _dateTime.UtcNow;

        // ── 8. Apply domain update ────────────────────────────────────────────
        // Product.Update() mutates Name, Description, Barcode, Price, CostPrice,
        // LowStockThreshold, CategoryId, SupplierId and calls SetUpdatedAudit().
        product.Update(
            name:               command.Name.Trim(),
            description:        command.Description?.Trim(),
            barcode:            barcode,
            price:              sellingPrice,
            costPrice:          purchasePrice,
            lowStockThreshold:  command.MinimumStock,
            categoryId:         command.CategoryId,
            supplierId:         command.SupplierId,
            updatedBy:          updatedBy,
            timestamp:          timestamp);

        // ── 9. Apply status change if needed ──────────────────────────────────
        // ChangeStatus() is a separate domain method — status transitions are
        // semantically distinct from scalar-field updates and may carry their
        // own domain events in the future.
        if (product.Status != newStatus)
            product.ChangeStatus(newStatus, updatedBy, timestamp);

        // ── 10. Persist ───────────────────────────────────────────────────────
        await _context.SaveChangesAsync(cancellationToken);

        // ── 11. Invalidate caches ─────────────────────────────────────────────
        await ProductCacheKeys.InvalidateProductAsync(_cache, command.Id, cancellationToken);

        // ── 12. Return ────────────────────────────────────────────────────────
        return new UpdateProductResponse(
            Id:      product.Id,
            Message: "Product updated successfully.");
    }
}
