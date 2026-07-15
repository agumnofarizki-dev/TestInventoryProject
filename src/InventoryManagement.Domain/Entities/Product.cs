using InventoryManagement.Domain.Common;
using InventoryManagement.Domain.Enums;
using InventoryManagement.Domain.Events;
using InventoryManagement.Domain.Exceptions;
using InventoryManagement.Domain.ValueObjects;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// Product aggregate root.
///
/// Invariants:
///   - CurrentStock can never go below zero (enforced in StockOut).
///   - LowStockThreshold must be non-negative.
///   - SKU is immutable after creation (enforced by no public setter + no Update overload).
///   - At most one ProductImage may have IsPrimary = true.
///   - StockIn / StockOut are the only valid paths to change CurrentStock.
///
/// Product.StockIn and Product.StockOut return the created InventoryTransaction.
/// The Application layer is responsible for persisting both the updated Product
/// and the new InventoryTransaction atomically within a single SaveChangesAsync call.
/// </summary>
public sealed class Product : SoftDeleteEntity
{
    private readonly List<ProductImage> _images = new();

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Sku Sku { get; private set; } = null!;
    public Barcode? Barcode { get; private set; }
    public Money Price { get; private set; } = Money.Zero;
    public Money? CostPrice { get; private set; }
    public int CurrentStock { get; private set; }
    public int LowStockThreshold { get; private set; }
    public ProductStatus Status { get; private set; }
    public Guid CategoryId { get; private set; }
    public Guid? SupplierId { get; private set; }

    public IReadOnlyCollection<ProductImage> Images => _images.AsReadOnly();

    // ── EF Core constructor ───────────────────────────────────────────────────
    private Product() { }

    // ── Constructor ──────────────────────────────────────────────────────────
    public Product(
        string name,
        string? description,
        Sku sku,
        Barcode? barcode,
        Money price,
        Money? costPrice,
        int initialStock,
        int lowStockThreshold,
        Guid categoryId,
        Guid? supplierId,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNull(sku, nameof(sku));
        Guard.AgainstNull(price, nameof(price));
        Guard.AgainstNegative(initialStock, nameof(initialStock));
        Guard.AgainstNegative(lowStockThreshold, nameof(lowStockThreshold));

        Name = name.Trim();
        Description = description?.Trim();
        Sku = sku;
        Barcode = barcode;
        Price = price;
        CostPrice = costPrice;
        CurrentStock = initialStock;
        LowStockThreshold = lowStockThreshold;
        Status = ProductStatus.Active;
        CategoryId = categoryId;
        SupplierId = supplierId;
        SetCreatedAudit(createdBy, timestamp);

        RaiseDomainEvent(new ProductCreatedEvent(Id, Sku.Value, Name, CategoryId, SupplierId));
    }

    // ── Mutations ─────────────────────────────────────────────────────────────

    public void Update(
        string name,
        string? description,
        Barcode? barcode,
        Money price,
        Money? costPrice,
        int lowStockThreshold,
        Guid categoryId,
        Guid? supplierId,
        Guid updatedBy,
        DateTime timestamp)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNull(price, nameof(price));
        Guard.AgainstNegative(lowStockThreshold, nameof(lowStockThreshold));

        Name = name.Trim();
        Description = description?.Trim();
        Barcode = barcode;
        Price = price;
        CostPrice = costPrice;
        LowStockThreshold = lowStockThreshold;
        CategoryId = categoryId;
        SupplierId = supplierId;
        SetUpdatedAudit(updatedBy, timestamp);

        RaiseDomainEvent(new ProductUpdatedEvent(Id, Sku.Value, Name));
    }

    public void ChangeStatus(ProductStatus status, Guid updatedBy, DateTime timestamp)
    {
        Status = status;
        SetUpdatedAudit(updatedBy, timestamp);
    }

    public override void Delete(Guid deletedBy, DateTime timestamp)
    {
        base.Delete(deletedBy, timestamp);
        RaiseDomainEvent(new ProductDeletedEvent(Id, Sku.Value, Name));
    }

    // ── Stock movements ───────────────────────────────────────────────────────

    /// <summary>
    /// Increases CurrentStock and creates the corresponding InventoryTransaction.
    /// The returned transaction MUST be persisted by the Application layer.
    /// </summary>
    public InventoryTransaction StockIn(
        int quantity,
        Guid? supplierId,
        string? referenceNumber,
        string? notes,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNonPositive(quantity, nameof(quantity));

        var stockBefore = CurrentStock;
        CurrentStock += quantity;
        SetUpdatedAudit(createdBy, timestamp);

        var transaction = new InventoryTransaction(
            Id, Sku.Value, Name,
            TransactionType.StockIn, quantity,
            stockBefore, CurrentStock,
            referenceNumber, notes,
            supplierId, timestamp, createdBy);

        RaiseDomainEvent(new StockInCreatedEvent(
            transaction.Id, Id, Sku.Value, Name,
            quantity, stockBefore, CurrentStock,
            supplierId, referenceNumber, timestamp));

        return transaction;
    }

    /// <summary>
    /// Decreases CurrentStock and creates the corresponding InventoryTransaction.
    /// Throws InsufficientStockException when quantity > CurrentStock.
    /// The returned transaction MUST be persisted by the Application layer.
    /// </summary>
    public InventoryTransaction StockOut(
        int quantity,
        string? referenceNumber,
        string? notes,
        Guid createdBy,
        DateTime timestamp)
    {
        Guard.AgainstNonPositive(quantity, nameof(quantity));

        if (quantity > CurrentStock)
            throw new InsufficientStockException(Id, quantity, CurrentStock);

        var stockBefore = CurrentStock;
        CurrentStock -= quantity;
        SetUpdatedAudit(createdBy, timestamp);

        var transaction = new InventoryTransaction(
            Id, Sku.Value, Name,
            TransactionType.StockOut, quantity,
            stockBefore, CurrentStock,
            referenceNumber, notes,
            null, timestamp, createdBy);

        RaiseDomainEvent(new StockOutCreatedEvent(
            transaction.Id, Id, Sku.Value, Name,
            quantity, stockBefore, CurrentStock,
            referenceNumber, timestamp));

        return transaction;
    }

    // ── Image management ──────────────────────────────────────────────────────

    /// <summary>
    /// Adds an image. If this is the first image, it automatically becomes primary.
    /// If isPrimary is true, the current primary image is demoted.
    /// </summary>
    public ProductImage AddImage(
        string imageUrl,
        string? altText,
        bool isPrimary)
    {
        var shouldBePrimary = isPrimary || _images.Count == 0;

        if (shouldBePrimary)
        {
            foreach (var existing in _images.Where(i => i.IsPrimary))
                existing.DemoteToNonPrimary();
        }

        var displayOrder = _images.Count;
        var image = new ProductImage(Id, imageUrl, altText, shouldBePrimary, displayOrder);
        _images.Add(image);
        return image;
    }

    /// <summary>
    /// Removes an image. If the removed image was primary and other images remain,
    /// the first remaining image is promoted to primary.
    /// </summary>
    public void RemoveImage(Guid imageId)
    {
        var image = _images.FirstOrDefault(i => i.Id == imageId);
        if (image is null) return;

        var wasPrimary = image.IsPrimary;
        _images.Remove(image);

        if (wasPrimary && _images.Count > 0)
            _images[0].PromoteToPrimary();
    }

    public void SetPrimaryImage(Guid imageId)
    {
        var target = _images.FirstOrDefault(i => i.Id == imageId);
        if (target is null)
            throw new NotFoundException(nameof(ProductImage), imageId);

        foreach (var img in _images.Where(i => i.IsPrimary))
            img.DemoteToNonPrimary();

        target.PromoteToPrimary();
    }
}
