namespace InventoryManagement.Application.Features.Product.GetProducts;

/// <summary>
/// HTTP input model for the Get Products endpoint.
///
/// <para>
/// Bound from the query string: <c>GET /api/v1/products?pageNumber=1&amp;pageSize=20</c>.
/// Both parameters have safe defaults so callers that omit them receive the first
/// page with a standard page size instead of a validation error.
/// </para>
/// </summary>
public sealed record GetProductsRequest(
    /// <summary>1-based page index.  Defaults to 1 (first page).</summary>
    int PageNumber = 1,

    /// <summary>Maximum number of items per page.  Defaults to 20.</summary>
    int PageSize = 20
);
