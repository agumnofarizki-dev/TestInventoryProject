using System.Diagnostics;
using System.Text.Json;
using InventoryManagement.Application.Common.Observability;
using InventoryManagement.Application.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace InventoryManagement.Infrastructure.Caching;

/// <summary>
/// <see cref="ICacheService"/> implementation backed by Redis via
/// <see cref="IDistributedCache"/> and <see cref="IConnectionMultiplexer"/>.
///
/// <para>
/// <strong>Two-surface design:</strong>
/// Standard cache reads and writes go through <see cref="IDistributedCache"/>
/// so the <see cref="RedisSettings.InstanceName"/> prefix is applied consistently
/// and transparently. Key enumeration for <see cref="RemoveByPrefixAsync"/> and
/// the lightweight EXISTS check in <see cref="ExistsAsync"/> go directly through
/// <see cref="IConnectionMultiplexer"/> to avoid unnecessary data transfer.
/// Both surfaces share the same singleton <see cref="ConnectionMultiplexer"/>
/// instance registered in <c>DependencyInjection.cs</c>.
/// </para>
///
/// <para>
/// <strong>Error contract:</strong>
/// Every public method absorbs <see cref="Exception"/> and logs a warning.
/// Read failures return a cache miss; write / delete failures are silently
/// discarded. The application always falls through to the source-of-truth query.
/// </para>
/// </summary>
public sealed class RedisCacheService : ICacheService
{
    private readonly IDistributedCache          _cache;
    private readonly IConnectionMultiplexer     _multiplexer;
    private readonly RedisSettings              _settings;
    private readonly ILogger<RedisCacheService> _logger;

    /// <summary>
    /// Shared JSON options for all serialisation operations.
    /// camelCase matches the JSON produced by ASP.NET Core's default serialiser,
    /// keeping Redis CLI output human-readable and consistent with API responses.
    /// WriteIndented=false minimises cache entry size.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented               = false
    };

    public RedisCacheService(
        IDistributedCache          cache,
        IConnectionMultiplexer     multiplexer,
        IOptions<RedisSettings>    settings,
        ILogger<RedisCacheService> logger)
    {
        _cache       = cache;
        _multiplexer = multiplexer;
        _settings    = settings.Value;
        _logger      = logger;
    }

    // ── GetAsync ──────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(key);

        using var activity = Telemetry.ActivitySource.StartActivity("Cache GET", ActivityKind.Client);
        activity?.SetTag("db.system", "redis");
        activity?.SetTag("cache.key", key);

        try
        {
            var bytes = await _cache.GetAsync(key, cancellationToken);
            if (bytes is null || bytes.Length == 0)
            {
                activity?.SetTag("cache.hit", false);
                AppMetrics.CacheMisses.Add(1);
                return null;
            }

            activity?.SetTag("cache.hit", true);
            AppMetrics.CacheHits.Add(1);
            return JsonSerializer.Deserialize<T>(bytes, SerializerOptions);
        }
        catch (Exception ex)
        {
            SetErrorStatus(activity, ex);
            activity?.SetTag("cache.hit", false);
            AppMetrics.CacheMisses.Add(1);
            _logger.LogWarning(ex, "Redis GET failed for key '{Key}'. Treating as cache miss.", key);
            return null;
        }
    }

    // ── SetAsync ──────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task SetAsync<T>(
        string            key,
        T                 value,
        TimeSpan?         absoluteExpiration = null,
        CancellationToken cancellationToken  = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        using var activity = Telemetry.ActivitySource.StartActivity("Cache SET", ActivityKind.Client);
        activity?.SetTag("db.system", "redis");
        activity?.SetTag("cache.key", key);

        // Tag the caller-supplied TTL when present. When absent, the configured
        // default applies (see RedisSettings for the value).
        if (absoluteExpiration.HasValue)
            activity?.SetTag("cache.ttl_ms", (long)absoluteExpiration.Value.TotalMilliseconds);

        try
        {
            var bytes   = JsonSerializer.SerializeToUtf8Bytes(value, SerializerOptions);
            var options = BuildEntryOptions(absoluteExpiration);
            await _cache.SetAsync(key, bytes, options, cancellationToken);
        }
        catch (Exception ex)
        {
            SetErrorStatus(activity, ex);
            _logger.LogWarning(ex, "Redis SET failed for key '{Key}'. Entry not cached.", key);
        }
    }

    // ── RemoveAsync ───────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        using var activity = Telemetry.ActivitySource.StartActivity("Cache DEL", ActivityKind.Client);
        activity?.SetTag("db.system", "redis");
        activity?.SetTag("cache.key", key);

        try
        {
            await _cache.RemoveAsync(key, cancellationToken);
        }
        catch (Exception ex)
        {
            SetErrorStatus(activity, ex);
            _logger.LogWarning(ex, "Redis DEL failed for key '{Key}'.", key);
        }
    }

    // ── RemoveByPrefixAsync ───────────────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>
    /// <para>
    /// Uses <c>IServer.Keys(pattern)</c> (backed by Redis <c>SCAN</c>) on each
    /// connected primary server to enumerate matching keys, then issues a single
    /// batched <c>DEL</c> command per server. This avoids N individual round-trips.
    /// </para>
    /// <para>
    /// The pattern is <c>"{InstanceName}{keyPrefix}*"</c>, matching the keys as
    /// they are stored in Redis (with the instance name prefix applied by
    /// <see cref="IDistributedCache"/>). The raw Redis key is passed directly to
    /// <c>IDatabase.KeyDeleteAsync</c> to avoid double-prefixing.
    /// </para>
    /// </remarks>
    public async Task RemoveByPrefixAsync(
        string            keyPrefix,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(keyPrefix);

        using var activity = Telemetry.ActivitySource.StartActivity("Cache SCAN", ActivityKind.Client);
        activity?.SetTag("db.system",        "redis");
        activity?.SetTag("cache.key_prefix", keyPrefix);

        try
        {
            var pattern     = $"{_settings.InstanceName}{keyPrefix}*";
            var database    = _multiplexer.GetDatabase();
            var totalDeleted = 0;

            foreach (var server in _multiplexer.GetServers())
            {
                // Skip replicas and disconnected nodes — only primary nodes own writes.
                if (!server.IsConnected || server.IsReplica)
                    continue;

                cancellationToken.ThrowIfCancellationRequested();

                // server.Keys() uses SCAN internally (cursor-paginated, O(N) amortised).
                // Collecting into an array enables a single batched DEL command.
                var keys = server.Keys(pattern: pattern).ToArray();

                if (keys.Length > 0)
                    await database.KeyDeleteAsync(keys);

                totalDeleted += keys.Length;

                _logger.LogDebug(
                    "Redis SCAN+DEL removed {Count} key(s) matching '{Pattern}'.",
                    keys.Length, pattern);
            }

            activity?.SetTag("cache.keys_deleted", totalDeleted);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            SetErrorStatus(activity, ex);
            _logger.LogWarning(ex, "Redis SCAN+DEL failed for prefix '{Prefix}'.", keyPrefix);
        }
    }

    // ── ExistsAsync ───────────────────────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>
    /// Sends a Redis <c>EXISTS</c> command via the multiplexer using the full
    /// prefixed key (<c>"{InstanceName}{key}"</c>). This is an O(1) command
    /// that transfers no value data, making it cheaper than a full <c>GET</c>.
    /// </remarks>
    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);

        using var activity = Telemetry.ActivitySource.StartActivity("Cache EXISTS", ActivityKind.Client);
        activity?.SetTag("db.system", "redis");
        activity?.SetTag("cache.key", key);

        try
        {
            // Build the full Redis key to match what IDistributedCache stores.
            var fullKey  = $"{_settings.InstanceName}{key}";
            var database = _multiplexer.GetDatabase();
            var exists   = await database.KeyExistsAsync(fullKey);
            activity?.SetTag("cache.exists", exists);
            return exists;
        }
        catch (Exception ex)
        {
            SetErrorStatus(activity, ex);
            _logger.LogWarning(ex, "Redis EXISTS failed for key '{Key}'. Returning false.", key);
            return false;
        }
    }

    // ── GetOrSetAsync ─────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public async Task<T> GetOrSetAsync<T>(
        string                           key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan?                        absoluteExpiration = null,
        CancellationToken                cancellationToken  = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(factory);

        var cached = await GetAsync<T>(key, cancellationToken);
        if (cached is not null)
            return cached;

        var value = await factory(cancellationToken);
        await SetAsync(key, value, absoluteExpiration, cancellationToken);
        return value;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private DistributedCacheEntryOptions BuildEntryOptions(TimeSpan? absoluteExpiration)
    {
        var options = new DistributedCacheEntryOptions();

        // Absolute expiration: use caller-supplied TTL, or fall back to the
        // configured default. Zero (or negative) disables absolute expiration.
        var absMinutes = _settings.DefaultAbsoluteExpirationMinutes;
        options.AbsoluteExpirationRelativeToNow =
            absoluteExpiration ?? (absMinutes > 0 ? TimeSpan.FromMinutes(absMinutes) : null);

        // Sliding expiration resets the TTL on every cache hit. Only applied
        // when configured > 0 and the caller did not supply an explicit TTL.
        var slideMinutes = _settings.DefaultSlidingExpirationMinutes;
        if (absoluteExpiration is null && slideMinutes > 0)
            options.SlidingExpiration = TimeSpan.FromMinutes(slideMinutes);

        return options;
    }

    /// <summary>
    /// Sets <see cref="ActivityStatusCode.Error"/> on the span and records an
    /// OTel-convention <c>exception</c> event. Called from every catch block so
    /// error recording is consistent across all Redis operations.
    /// </summary>
    private static void SetErrorStatus(Activity? activity, Exception ex)
    {
        if (activity is null) return;
        activity.SetStatus(ActivityStatusCode.Error, ex.Message);
        activity.AddEvent(new ActivityEvent(
            "exception",
            tags: new ActivityTagsCollection
            {
                { "exception.type",    ex.GetType().FullName! },
                { "exception.message", ex.Message             },
            }));
    }
}
