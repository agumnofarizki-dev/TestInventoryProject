using InventoryManagement.Application.Interfaces;

namespace InventoryManagement.API.IntegrationTests;

/// <summary>
/// No-op <see cref="ICacheService"/> used in integration tests.
///
/// <para>
/// Every <c>GetAsync</c> returns <c>null</c> (cache miss), every write is a
/// no-op, and <c>GetOrSetAsync</c> always delegates to the factory.  This
/// keeps each integration test isolated from Redis and from every other test
/// that shares the same cache key.
/// </para>
/// </summary>
internal sealed class NullCacheService : ICacheService
{
    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
        => Task.FromResult<T?>(null);

    public Task SetAsync<T>(string key, T value, TimeSpan? absoluteExpiration = null,
        CancellationToken cancellationToken = default)
        where T : class
        => Task.CompletedTask;

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task RemoveByPrefixAsync(string keyPrefix, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    public async Task<T> GetOrSetAsync<T>(string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? absoluteExpiration = null,
        CancellationToken cancellationToken = default)
        where T : class
        => await factory(cancellationToken);
}
