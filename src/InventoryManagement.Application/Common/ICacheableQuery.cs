namespace InventoryManagement.Application.Common;

/// <summary>
/// Combines <see cref="IQuery{TResponse}"/> with <see cref="ICacheable"/> to
/// produce a read-only, cache-aware CQRS query.
///
/// <para>
/// <strong>What this gives you:</strong><br/>
/// Any query implementing this interface automatically participates in the
/// MediatR caching pipeline. On cache hit the handler is bypassed entirely;
/// on cache miss the handler runs, its successful result is stored in Redis,
/// and subsequent requests are served from the cache.
/// </para>
///
/// <para>
/// <strong>Usage:</strong>
/// <code>
/// public sealed record GetAllProductsQuery(int Page, int PageSize)
///     : ICacheableQuery&lt;PagedResult&lt;ProductSummaryDto&gt;&gt;
/// {
///     public string               CacheKey        =&gt; ProductCacheKeys.Paged(Page, PageSize);
///     public CacheExpirationPolicy ExpirationPolicy =&gt; CacheExpirationPolicy.Product;
///     public bool                 SkipCache        =&gt; false;
/// }
/// </code>
/// </para>
///
/// <para>
/// <strong>Commands are explicitly excluded:</strong><br/>
/// Only <see cref="IQuery{TResponse}"/> — never <c>ICommand</c> or
/// <c>ICommand{T}</c> — may implement this interface, enforced by the type
/// hierarchy. The <see cref="Behaviors.CachingBehavior{TRequest,TResponse}"/>
/// enforces this further with a compile-time constraint on the request type.
/// </para>
/// </summary>
/// <typeparam name="TResponse">
/// The payload type returned on success (unwrapped from <see cref="Result{TResponse}"/>).
/// </typeparam>
public interface ICacheableQuery<TResponse> : IQuery<TResponse>, ICacheable;
