namespace InventoryManagement.Application.Features.Product.Search;

/// <summary>
/// Lean product projection returned as a single search-result row.
///
/// <para>
/// Deliberately omits images, description, cost price, audit timestamps,
/// and supplier — they are not needed to render a search results list and
/// fetching them would increase payload size and SQL column reads for every
/// row on every page.  Clients that need full detail should follow up with
/// <c>GET /api/v1/products/{id}</c>.
/// </para>
///
/// <para>
/// <see cref="Barcode"/> is included because it is one of the matched fields;
/// displaying it lets the caller confirm which field produced the match.
/// </para>
///
/// <para>
/// <see cref="IsLowStock"/> is a computed convenience field
/// (<c>CurrentStock &lt;= LowStockThreshold</c>) so clients do not need to
/// re-implement the threshold comparison client-side.
/// </para>
/// </summary>
/// <remarks>
/// Uses <c>init</c>-property style rather than a positional record.
/// AutoMapper's <c>ProjectTo&lt;T&gt;()</c> generates a
/// <c>MemberInitExpression</c> that requires a parameterless constructor.
/// Positional records have no default constructor, which causes EF Core's
/// LINQ evaluator to throw at runtime ("does not have a default constructor").
/// </remarks>
public sealed record SearchProductsResponse
{
    /// <summary>Unique identifier of the product.</summary>
    public Guid Id { get; init; }

    /// <summary>Display name.</summary>
    public string Name { get; init; } = default!;

    /// <summary>Normalised (upper-case) SKU.</summary>
    public string Sku { get; init; } = default!;

    /// <summary>
    /// Optional barcode.  Returned so callers can highlight the matched field.
    /// </summary>
    public string? Barcode { get; init; }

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
}
