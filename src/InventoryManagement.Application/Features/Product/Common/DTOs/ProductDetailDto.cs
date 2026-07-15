namespace InventoryManagement.Application.Features.Product.Common.Dtos;

/// <summary>
/// Companion DTO representing a single image within a <see cref="ProductDetailDto"/>.
///
/// <para>
/// Images are managed through the <c>Product</c> aggregate root and are only
/// meaningful in the context of a single-product view, so this type is deliberately
/// scoped to the detail response rather than being a top-level contract.
/// </para>
/// </summary>
public sealed record ProductImageDto(
    Guid   Id,
    string ImageUrl,
    string? AltText,
    bool   IsPrimary,
    int    DisplayOrder
);

/// <summary>
/// Full product representation returned by single-product read endpoints.
///
/// <para>
/// <strong>Why this DTO exists:</strong><br/>
/// <c>GET /products/{id}</c> is the canonical "product detail page" endpoint.
/// Consumers (product editors, admin panels, mobile detail screens) need every
/// piece of information about the product including images and the complete audit
/// trail.  Sending this payload in a list response would be prohibitively expensive,
/// but for a single-resource fetch the additional fields are essential.
/// </para>
///
/// <para>
/// Additional fields compared to <see cref="ProductDto"/>:
/// <list type="bullet">
///   <item><see cref="Images"/> — full ordered image collection with primary flag</item>
///   <item><see cref="CreatedBy"/> / <see cref="UpdatedBy"/> — full audit identity, not just timestamps</item>
/// </list>
/// </para>
/// </summary>
public sealed record ProductDetailDto(
    /// <summary>Unique identifier of the product.</summary>
    Guid Id,

    /// <summary>Display name.</summary>
    string Name,

    /// <summary>Optional long description.</summary>
    string? Description,

    /// <summary>Normalised (upper-case) SKU. Immutable after creation.</summary>
    string Sku,

    /// <summary>Optional barcode (EAN-13, UPC-A, QR, etc.).</summary>
    string? Barcode,

    /// <summary>Current selling price, rounded to 2 decimal places.</summary>
    decimal Price,

    /// <summary>Optional cost / purchase price.</summary>
    decimal? CostPrice,

    /// <summary>Current on-hand stock quantity.</summary>
    int CurrentStock,

    /// <summary>Stock level at which a low-stock alert is raised.</summary>
    int LowStockThreshold,

    /// <summary><c>true</c> when <c>CurrentStock &lt;= LowStockThreshold</c>.</summary>
    bool IsLowStock,

    /// <summary>
    /// Lifecycle state as a string.
    /// Possible values: <c>"Active"</c>, <c>"Inactive"</c>, <c>"Discontinued"</c>.
    /// </summary>
    string Status,

    /// <summary>Foreign key of the category this product belongs to.</summary>
    Guid CategoryId,

    /// <summary>Optional foreign key of the preferred supplier.</summary>
    Guid? SupplierId,

    /// <summary>Ordered image collection. Empty list when no images are assigned.</summary>
    IReadOnlyList<ProductImageDto> Images,

    /// <summary>UTC timestamp when the product was created.</summary>
    DateTime CreatedAt,

    /// <summary>Id of the user who created the product.</summary>
    Guid CreatedBy,

    /// <summary>UTC timestamp of the most recent update.</summary>
    DateTime UpdatedAt,

    /// <summary>Id of the user who last updated the product.</summary>
    Guid UpdatedBy
);
