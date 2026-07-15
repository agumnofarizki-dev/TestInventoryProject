using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Product.GetProducts;

/// <summary>
/// MediatR query that returns a paginated list of products sorted by name.
///
/// <para>
/// Implements <see cref="IQuery{TResponse}"/> so the handler is constrained to
/// return <c>Result&lt;PagedResult&lt;GetProductsResponse&gt;&gt;</c> and participates
/// in the Railway-Oriented pipeline without special-casing.
/// </para>
///
/// <para>
/// Does not carry filter or sort parameters — those belong to future extensions
/// of this query.  Adding them will not break existing callers because the
/// controller always constructs the query from the request record.
/// </para>
///
/// <para>
/// Does not implement <c>IAuthorizedRequest</c>.  The product list is accessible
/// to any authenticated session; fine-grained access control (e.g. role-based
/// column masking for cost price) can be introduced at the handler level when
/// the requirement arises.
/// </para>
/// </summary>
public sealed record GetProductsQuery(
    int PageNumber,
    int PageSize
) : ICacheableQuery<PagedResult<GetProductsResponse>>
{
    public string               CacheKey        => ProductCacheKeys.Paged(PageNumber, PageSize);
    public CacheExpirationPolicy ExpirationPolicy => CacheExpirationPolicy.Product;
    public bool                 SkipCache        => false;
}
