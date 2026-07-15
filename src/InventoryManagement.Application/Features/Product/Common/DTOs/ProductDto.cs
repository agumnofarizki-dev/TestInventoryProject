namespace InventoryManagement.Application.Features.Product.Common.Dtos;

/// <summary>
/// General-purpose product snapshot.
///
/// <para>
/// <strong>Why this DTO exists:</strong><br/>
/// Not every endpoint needs the lean projection of <see cref="ProductListItemDto"/>
/// or the heavy payload of <see cref="ProductDetailDto"/>.  <c>ProductDto</c> is the
/// "standard" product representation — all domain-significant fields are present,
/// images are excluded (use <see cref="ProductDetailDto"/> when images matter), and
/// deep audit fields (CreatedBy Guid, UpdatedBy Guid) are omitted for brevity.
/// </para>
///
/// <para>
/// Typical consumers: embedded product objects in order/transaction responses,
/// internal cross-feature references, and any read endpoint that does not justify
/// a dedicated projection.
/// </para>
///
/// <para>
/// <strong>Why immutable record:</strong><br/>
/// DTOs cross layer and process boundaries (serialisation, caching, mapping pipelines).
/// Making them immutable eliminates accidental mutation, enables value-equality
/// comparisons for free (useful in tests and cache checks), and communicates intent:
/// a DTO is a read-only snapshot, not an object with behaviour.
/// </para>
/// </summary>
public sealed record ProductDto(
    /// <summary>Unique identifier of the product.</summary>
    Guid Id,

    /// <summary>Display name.</summary>
    string Name,

    /// <summary>Optional long description.</summary>
    string? Description,

    /// <summary>Normalised (upper-case) stock-keeping unit. Immutable after creation.</summary>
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

    /// <summary>
    /// Pre-computed convenience flag: <c>true</c> when
    /// <see cref="CurrentStock"/> &lt;= <see cref="LowStockThreshold"/>.
    /// Computed by the query handler; the DTO itself contains no logic.
    /// </summary>
    bool IsLowStock,

    /// <summary>
    /// Lifecycle state expressed as a string so that the API contract is
    /// decoupled from the domain enum's integer values.
    /// Possible values: <c>"Active"</c>, <c>"Inactive"</c>, <c>"Discontinued"</c>.
    /// </summary>
    string Status,

    /// <summary>Foreign key of the category this product belongs to.</summary>
    Guid CategoryId,

    /// <summary>Optional foreign key of the preferred supplier.</summary>
    Guid? SupplierId,

    /// <summary>UTC timestamp when the product was created.</summary>
    DateTime CreatedAt,

    /// <summary>UTC timestamp of the most recent update.</summary>
    DateTime UpdatedAt
);
