namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Technology-agnostic distributed caching abstraction consumed by query handlers.
///
/// <para>
/// <strong>Key convention:</strong>
/// Keys follow the pattern <c>"{Entity}:{Discriminator}"</c>, where the entity
/// segment groups related entries for prefix-based invalidation and the
/// discriminator uniquely identifies the specific cached projection.
/// Examples: <c>"Products:All"</c>, <c>"Product:3fa85f64"</c>,
/// <c>"Products:page:1:20:Active"</c>.
/// </para>
///
/// <para>
/// <strong>Null semantics:</strong>
/// <see cref="GetAsync{T}"/> returns <c>null</c> exclusively to signal a
/// <em>cache miss</em> — the key is absent or has expired. The cache never
/// stores a <c>null</c> value; <see cref="SetAsync{T}"/> rejects <c>null</c>
/// values with <see cref="ArgumentNullException"/>.
/// </para>
///
/// <para>
/// <strong>Type constraint:</strong>
/// The <c>where T : class</c> constraint intentionally restricts caching to
/// reference types (DTOs, collections, response records). Value types do not
/// need caching in this domain; if a scenario requires it, wrap the value in
/// a DTO before caching.
/// </para>
///
/// <para>
/// <strong>Error contract:</strong>
/// Implementations must never propagate Redis / network failures to callers.
/// <see cref="GetAsync{T}"/> returns <c>null</c> on error (treated as a miss),
/// <see cref="ExistsAsync"/> returns <c>false</c>, and write / delete operations
/// are silently absorbed. All failures are logged as warnings.
/// </para>
/// </summary>
public interface ICacheService
{
    /// <summary>
    /// Returns the cached value for <paramref name="key"/>, or <c>null</c>
    /// when the key is absent, expired, or when a cache error occurs.
    /// </summary>
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class;

    /// <summary>
    /// Stores <paramref name="value"/> under <paramref name="key"/>.
    /// </summary>
    /// <param name="key">Non-null, non-empty cache key unique within the application.</param>
    /// <param name="value">Non-null object to cache.</param>
    /// <param name="absoluteExpiration">
    /// How long the entry lives before automatic eviction regardless of access.
    /// Pass <c>null</c> to use the provider's configured default TTL.
    /// </param>
    /// <param name="cancellationToken">Propagates notification that the operation should be cancelled.</param>
    Task SetAsync<T>(
        string            key,
        T                 value,
        TimeSpan?         absoluteExpiration    = null,
        CancellationToken cancellationToken     = default)
        where T : class;

    /// <summary>
    /// Removes the entry for <paramref name="key"/>. No-op when the key does not exist.
    /// </summary>
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes all entries whose Redis keys begin with
    /// <c>"{InstanceName}{keyPrefix}"</c>.
    ///
    /// <para>
    /// Implemented via a Redis <c>SCAN</c> + batched <c>DEL</c> on the primary
    /// server node(s). Call only during cache invalidation events — not in
    /// per-request hot paths.
    /// </para>
    ///
    /// <para>
    /// In Redis Cluster mode, SCAN runs per-shard so all primary nodes are
    /// iterated automatically.
    /// </para>
    /// </summary>
    Task RemoveByPrefixAsync(string keyPrefix, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns <c>true</c> when a non-expired entry exists for <paramref name="key"/>;
    /// <c>false</c> when the key is absent, expired, or when a cache error occurs.
    /// </summary>
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the cached value for <paramref name="key"/> if present; otherwise
    /// invokes <paramref name="factory"/>, stores the result, and returns it.
    /// </summary>
    Task<T> GetOrSetAsync<T>(
        string                           key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan?                        absoluteExpiration = null,
        CancellationToken                cancellationToken  = default)
        where T : class;
}

