namespace InventoryManagement.Application.Features.Product.Search;

/// <summary>
/// HTTP input model for the Search Products endpoint.
///
/// <para>
/// Bound from the query string:
/// <c>GET /api/v1/products/search?keyword=bolt&amp;pageNumber=1&amp;pageSize=20</c>.
/// </para>
///
/// <para>
/// <see cref="Keyword"/> is the raw, user-supplied search term.
/// The handler normalises it (trims whitespace, lowercases) before building
/// the SQL predicate, so callers do not need to pre-process the value.
/// </para>
/// </summary>
public sealed record SearchProductsRequest(
    /// <summary>
    /// Free-text search term matched case-insensitively against product
    /// Name, SKU, and Barcode.
    /// </summary>
    string Keyword,

    /// <summary>1-based page index.  Defaults to 1 (first page).</summary>
    int PageNumber = 1,

    /// <summary>Maximum number of items per page.  Defaults to 20.</summary>
    int PageSize = 20
);
