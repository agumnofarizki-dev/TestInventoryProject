using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Features.Product.Search;

/// <summary>
/// MediatR query that returns a paginated search result for products matched
/// against a free-text keyword.
///
/// <para>
/// Implements <see cref="IQuery{TResponse}"/> so the handler participates in
/// the Railway-Oriented pipeline and the controller can call
/// <c>result.Match(onSuccess, onFailure)</c> uniformly.
/// </para>
///
/// <para>
/// <strong>Separation from <c>GetProductsQuery</c>:</strong>
/// Search is modelled as a separate query intentionally.  Its SQL shape
/// (three-column OR predicate, future full-text index, caching strategy)
/// diverges substantially from the plain paginated list.  A single query
/// with an optional keyword parameter would make the handler and mapping
/// harder to test, cache, and optimise independently.
/// </para>
///
/// <para>
/// Does not implement <c>IAuthorizedRequest</c>: the product search is
/// accessible to any authenticated session.
/// </para>
///
/// <para>
/// <strong>Redis cache key hint:</strong>
/// This record is immutable and structurally equatable, making it a suitable
/// cache key once a caching layer is introduced:
/// <c>$"products:search:{Keyword}:{PageNumber}:{PageSize}"</c>.
/// </para>
/// </summary>
public sealed record SearchProductsQuery(
    /// <summary>
    /// Normalised free-text search term.
    /// The controller passes the raw keyword; the handler normalises it.
    /// </summary>
    string Keyword,

    /// <summary>1-based page index.</summary>
    int PageNumber,

    /// <summary>Maximum number of items per page.</summary>
    int PageSize
) : IQuery<PagedResult<SearchProductsResponse>>;
