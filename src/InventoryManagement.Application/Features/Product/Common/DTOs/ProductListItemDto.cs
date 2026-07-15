namespace InventoryManagement.Application.Features.Product.Common.Dtos;

/// <summary>
/// Lean product projection used in paginated list responses.
///
/// <para>
/// <strong>Why this DTO exists:</strong><br/>
/// A paginated endpoint (<c>GET /products</c>) may return hundreds of items.
/// Sending the full product payload — including description, barcode, cost price,
/// images, and audit fields — for every row is wasteful.  <c>ProductListItemDto</c>
/// carries only the fields a consumer needs to render a product row in a grid or
/// search results page: identity, key attributes, stock state, and the primary
/// image for a thumbnail.
/// </para>
///
/// <para>
/// Fields deliberately excluded compared to <see cref="ProductDto"/>:
/// <list type="bullet">
///   <item><see cref="ProductDto.Description"/> — long text, not needed in a list</item>
///   <item><see cref="ProductDto.Barcode"/> — operational detail, not display-critical</item>
///   <item><see cref="ProductDto.CostPrice"/> — may be sensitive; excluded from list view</item>
///   <item><see cref="ProductDto.LowStockThreshold"/> — threshold is internal; <see cref="IsLowStock"/> flag is sufficient</item>
///   <item><see cref="ProductDto.SupplierId"/> — not relevant in a product list</item>
///   <item>Audit timestamps — not rendered in list rows</item>
/// </list>
/// </para>
/// </summary>
public sealed record ProductListItemDto(
    /// <summary>Unique identifier of the product.</summary>
    Guid Id,

    /// <summary>Display name.</summary>
    string Name,

    /// <summary>Normalised (upper-case) SKU.</summary>
    string Sku,

    /// <summary>Current selling price, rounded to 2 decimal places.</summary>
    decimal Price,

    /// <summary>Current on-hand stock quantity.</summary>
    int CurrentStock,

    /// <summary>
    /// <c>true</c> when <c>CurrentStock &lt;= LowStockThreshold</c>.
    /// Replaces exposing the raw threshold value in the list view.
    /// </summary>
    bool IsLowStock,

    /// <summary>
    /// Lifecycle state as a string.
    /// Possible values: <c>"Active"</c>, <c>"Inactive"</c>, <c>"Discontinued"</c>.
    /// </summary>
    string Status,

    /// <summary>Foreign key of the category this product belongs to.</summary>
    Guid CategoryId,

    /// <summary>
    /// URL of the primary image, or <c>null</c> when no images are assigned.
    /// Enables thumbnail rendering without loading the full images collection.
    /// </summary>
    string? PrimaryImageUrl
);
