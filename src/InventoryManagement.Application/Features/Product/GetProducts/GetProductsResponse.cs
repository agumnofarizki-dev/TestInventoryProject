namespace InventoryManagement.Application.Features.Product.GetProducts;

/// <summary>
/// Lean product projection returned as a single item within a paginated list.
///
/// <para>
/// Contains only the fields needed to render a product row on the Products page:
/// identity, key attributes, stock state, and a thumbnail URL.  Verbose or
/// sensitive fields (description, barcode, cost price, audit timestamps) are
/// deliberately excluded to minimise payload size and protect margin data.
/// </para>
///
/// <para>
/// The full product detail — including images, audit trail, and all value-object
/// fields — is served by the separate <c>GET /api/v1/products/{id}</c> endpoint
/// whose handler returns <c>GetProductByIdResponse</c>.
/// </para>
/// </summary>
/// <remarks>
/// Uses <c>init</c>-property style (not a positional record) so that
/// AutoMapper's <c>ProjectTo&lt;GetProductsResponse&gt;()</c> can generate a
/// <c>MemberInitExpression</c> with a parameterless constructor.  Positional
/// records have no default constructor, which causes EF Core's LINQ evaluator
/// to throw "does not have a default constructor" at runtime.
/// </remarks>
public sealed record GetProductsResponse
{
    /// <summary>Unique identifier of the product.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string Name { get; init; } = default!;

    /// <summary>Normalised (upper-case) SKU.</summary>
    public string Sku { get; init; } = default!;

    /// <summary>Current selling price, rounded to 2 decimal places.</summary>
    public decimal Price { get; init; }

    /// <summary>Current on-hand stock quantity.</summary>
    public int CurrentStock { get; init; }

    /// <summary><c>true</c> when <c>CurrentStock &lt;= LowStockThreshold</c>.</summary>
    public bool IsLowStock { get; init; }

    /// <summary>
    /// Lifecycle state as a string.
    /// Possible values: <c>"Active"</c>, <c>"Inactive"</c>, <c>"Discontinued"</c>.
    /// </summary>
    public string Status { get; init; } = default!;

    /// <summary>Foreign key of the category this product belongs to.</summary>
    public Guid CategoryId { get; init; }

    /// <summary>
    /// URL of the primary image, or <c>null</c> when no images are assigned.
    /// Enables thumbnail rendering without loading the full images collection.
    /// </summary>
    public string? PrimaryImageUrl { get; init; }
}
