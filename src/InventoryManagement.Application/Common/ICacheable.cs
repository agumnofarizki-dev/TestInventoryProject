namespace InventoryManagement.Application.Common;

/// <summary>
/// Non-generic marker interface carried by any request that opts in to the
/// MediatR caching pipeline via <see cref="ICacheableQuery{TResponse}"/>.
///
/// <para>
/// The <see cref="Behaviors.CachingBehavior{TRequest,TResponse}"/> checks for this
/// interface at runtime with a lightweight type-test, so only implementing
/// types incur the cache look-up overhead. All other requests pass through
/// the behavior with zero overhead.
/// </para>
///
/// <para>
/// Implement this interface indirectly through
/// <see cref="ICacheableQuery{TResponse}"/>, not directly.
/// </para>
/// </summary>
public interface ICacheable
{
    /// <summary>
    /// The Redis key used to store and retrieve this request's response.
    ///
    /// <para>
    /// Use the strongly-typed factory methods in <c>Application/CacheKeys/</c>
    /// (e.g. <c>ProductCacheKeys.ById(Id)</c>) rather than inline string literals.
    /// </para>
    ///
    /// <para>
    /// The key is used verbatim; the Redis instance-name prefix is prepended
    /// transparently by the cache infrastructure layer.
    /// </para>
    /// </summary>
    string CacheKey { get; }

    /// <summary>
    /// Selects the TTL bucket applied to this cached entry.
    /// The <see cref="Behaviors.CachingBehavior{TRequest,TResponse}"/> resolves
    /// the concrete <see cref="TimeSpan"/> from <see cref="CacheOptions"/> at
    /// runtime, keeping TTL values in configuration rather than hardcoded in
    /// query records.
    /// </summary>
    CacheExpirationPolicy ExpirationPolicy { get; }

    /// <summary>
    /// When <c>true</c>, the behavior bypasses the cache READ for this
    /// specific request invocation and goes directly to the handler.
    /// The handler's successful response is still written back to the cache,
    /// effectively acting as a forced cache-refresh operation.
    ///
    /// <para>
    /// Defaults to <c>false</c> for normal cache-aware queries.
    /// </para>
    /// </summary>
    bool SkipCache { get; }
}
