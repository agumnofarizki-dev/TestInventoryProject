using InventoryManagement.Application.Features.Product.Common.Dtos;

namespace InventoryManagement.Application.Features.Product.GetById;

/// <summary>
/// Full product detail returned by the Get Product By Id query.
///
/// <para>
/// Contains every piece of information about a single product that an
/// editor, admin panel, or product detail page would need:
/// all scalar fields, the ordered image collection, and the complete audit trail.
/// </para>
///
/// <para>
/// Value objects from the domain are unwrapped to plain CLR scalars by AutoMapper
/// (<c>Sku.Value → Sku</c>, <c>Price.Amount → Price</c>, etc.) so the response
/// is serialisation-friendly and carries no domain dependencies.
/// </para>
///
/// <para>
/// <see cref="IsLowStock"/> is a computed field derived from
/// <c>CurrentStock &lt;= LowStockThreshold</c>.  Clients can use it directly without
/// repeating the threshold comparison.
/// </para>
/// </summary>
public sealed record GetProductByIdResponse
{
    /// <summary>Unique identifier of the product.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string Name { get; init; } = default!;

    /// <summary>Optional long description.</summary>
    public string? Description { get; init; }

    /// <summary>Normalised (upper-case) SKU.  Immutable after creation.</summary>
    public string Sku { get; init; } = default!;

    /// <summary>Optional barcode (EAN-13, UPC-A, QR, etc.).</summary>
    public string? Barcode { get; init; }

    /// <summary>Current selling price, rounded to 2 decimal places.</summary>
    public decimal Price { get; init; }

    /// <summary>Optional cost / purchase price.</summary>
    public decimal? CostPrice { get; init; }

    /// <summary>Current on-hand stock quantity.</summary>
    public int CurrentStock { get; init; }

    /// <summary>Stock level at which a low-stock alert is raised.</summary>
    public int LowStockThreshold { get; init; }

    /// <summary><c>true</c> when <c>CurrentStock &lt;= LowStockThreshold</c>.</summary>
    public bool IsLowStock { get; init; }

    /// <summary>
    /// Lifecycle state as a string.
    /// Possible values: <c>"Active"</c>, <c>"Inactive"</c>, <c>"Discontinued"</c>.
    /// </summary>
    public string Status { get; init; } = default!;

    /// <summary>Foreign key of the category this product belongs to.</summary>
    public Guid CategoryId { get; init; }

    /// <summary>Optional foreign key of the preferred supplier.</summary>
    public Guid? SupplierId { get; init; }

    /// <summary>Ordered image collection.  Empty list when no images are assigned.</summary>
    public IReadOnlyList<ProductImageDto> Images { get; init; } = [];

    /// <summary>UTC timestamp when the product was created.</summary>
    public DateTime CreatedAt { get; init; }

    /// <summary>Id of the user who created the product.</summary>
    public Guid CreatedBy { get; init; }

    /// <summary>UTC timestamp of the most recent update.</summary>
    public DateTime UpdatedAt { get; init; }

    /// <summary>Id of the user who last updated the product.</summary>
    public Guid UpdatedBy { get; init; }
}
