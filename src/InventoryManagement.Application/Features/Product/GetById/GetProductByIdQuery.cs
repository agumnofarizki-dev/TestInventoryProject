using InventoryManagement.Application.CacheKeys;
using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Product.GetById;

/// <summary>
/// MediatR query that fetches a single product by its unique identifier.
///
/// <para>
/// Implements <see cref="IQuery{TResponse}"/> so the handler is constrained to
/// return <c>Result&lt;GetProductByIdResponse&gt;</c> and participates in the
/// Railway-Oriented pipeline uniformly with every other query in the system.
/// </para>
///
/// <para>
/// Queries are <strong>read-only by contract</strong>: a type implementing
/// <see cref="IQuery{TResponse}"/> signals to the pipeline and to reviewers that
/// this operation must not mutate any state.  Pipeline behaviours can enforce this
/// constraint at compile time by restricting generic bounds to
/// <c>IQuery&lt;T&gt;</c> rather than checking intent at runtime.
/// </para>
///
/// <para>
/// Does not implement <c>IAuthorizedRequest</c>: product detail pages are intended
/// to be reachable by authenticated users without a specific role restriction.
/// Fine-grained access control can be added to the handler or a dedicated
/// behaviour when the requirement arises.
/// </para>
/// </summary>
public sealed record GetProductByIdQuery(Guid Id) : ICacheableQuery<GetProductByIdResponse>
{
    public string               CacheKey        => ProductCacheKeys.ById(Id);
    public CacheExpirationPolicy ExpirationPolicy => CacheExpirationPolicy.Product;
    public bool                 SkipCache        => false;
}
