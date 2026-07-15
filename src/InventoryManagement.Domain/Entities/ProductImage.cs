using InventoryManagement.Domain.Common;

namespace InventoryManagement.Domain.Entities;

/// <summary>
/// A single image associated with a product.
/// Managed exclusively through the Product aggregate root — never created
/// independently by the Application layer.
///
/// Invariant: exactly one image per product must have IsPrimary = true
/// (enforced by Product.AddImage and Product.RemoveImage).
/// </summary>
public sealed class ProductImage : BaseEntity
{
    public Guid ProductId { get; private set; }
    public string ImageUrl { get; private set; } = string.Empty;
    public string? AltText { get; private set; }
    public bool IsPrimary { get; private set; }
    public int DisplayOrder { get; private set; }

    // ── EF Core constructor ───────────────────────────────────────────────────
    private ProductImage() { }

    // ── Domain constructor (internal: only Product.AddImage may create images) ─
    internal ProductImage(
        Guid productId,
        string imageUrl,
        string? altText,
        bool isPrimary,
        int displayOrder)
    {
        Guard.AgainstNullOrWhiteSpace(imageUrl, nameof(imageUrl));

        ProductId = productId;
        ImageUrl = imageUrl.Trim();
        AltText = altText?.Trim();
        IsPrimary = isPrimary;
        DisplayOrder = displayOrder;
    }

    internal void PromoteToPrimary() => IsPrimary = true;

    internal void DemoteToNonPrimary() => IsPrimary = false;

    internal void UpdateDisplayOrder(int order) => DisplayOrder = order;
}
