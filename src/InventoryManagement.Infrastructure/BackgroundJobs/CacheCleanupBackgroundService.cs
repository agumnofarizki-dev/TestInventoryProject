using InventoryManagement.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Periodically removes stale entries from the distributed cache.
///
/// <para>
/// <strong>Current behaviour (placeholder):</strong> the actual eviction
/// strategy is not yet defined.  This service logs the intent and invokes
/// prefix-based removal on the key groups that are most volatile
/// (<c>"Dashboard:"</c> and <c>"Products:"</c> prefix families).  When a
/// proper eviction policy is agreed (e.g. TTL audit, LRU tracking), the
/// implementation inside <see cref="ExecuteJobAsync"/> is the only place that
/// needs to change — the surrounding loop, OTel tracing, and health-check
/// integration are inherited from <see cref="BackgroundJobBase"/> and require
/// no modifications.
/// </para>
///
/// <para>
/// <strong>Why prefix-based cleanup?</strong>
/// Redis TTL handles expiry for individual entries. The cache cleanup job targets
/// entries that might linger beyond their useful life due to soft-deleted entities
/// or stale pagination caches that were never explicitly invalidated.
/// </para>
///
/// <para>
/// <strong>Scoped service access:</strong>
/// <see cref="ICacheService"/> is accessed via <see cref="IServiceScopeFactory"/>
/// to correctly handle its registered lifetime.  Background services are
/// singletons; creating a scope per execution prevents lifetime mismatch issues.
/// </para>
/// </summary>
public sealed class CacheCleanupBackgroundService : BackgroundJobBase
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BackgroundJobSettings _settings;
    private readonly ILogger<CacheCleanupBackgroundService> _logger;

    /// <inheritdoc/>
    protected override string JobName => "CacheCleanup";

    /// <inheritdoc/>
    protected override TimeSpan Interval => _settings.CacheCleanupInterval;

    /// <inheritdoc/>
    protected override TimeSpan InitialDelay => _settings.InitialDelay;

    /// <inheritdoc/>
    protected override ILogger Logger => _logger;

    public CacheCleanupBackgroundService(
        IServiceScopeFactory                     scopeFactory,
        IOptions<BackgroundJobSettings>          settings,
        ILogger<CacheCleanupBackgroundService>   logger,
        BackgroundJobStatusTracker               statusTracker)
        : base(statusTracker)
    {
        _scopeFactory = scopeFactory;
        _settings     = settings.Value;
        _logger       = logger;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteJobAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<ICacheService>();

        // ── Placeholder cleanup logic ──────────────────────────────────────────
        // A full eviction strategy (LRU audit, orphaned-key detection, etc.) is
        // deferred until the caching contract is finalised.
        //
        // The two prefix groups below are the most likely candidates for staleness:
        //   - "Dashboard:"  — time-windowed aggregates that rarely receive
        //                     explicit invalidation from command handlers.
        //   - "Products:"   — pagination caches that may linger after
        //                     soft-deletes that only invalidate the specific
        //                     "Product:{id}" entry.
        //
        // Calling RemoveByPrefixAsync with these groups is a safe, conservative
        // approach: a cache miss forces a fresh database read, which is always
        // correct even if slightly slower.

        var prefixesToClean = new[]
        {
            "Dashboard:",
            // "Products:"  — uncomment when a reviewed eviction policy is agreed
        };

        var removed = 0;

        foreach (var prefix in prefixesToClean)
        {
            _logger.LogDebug("CacheCleanup removing entries with prefix {Prefix}", prefix);

            await cacheService.RemoveByPrefixAsync(prefix, cancellationToken);
            removed++;
        }

        _logger.LogInformation(
            "CacheCleanup completed: cleared {PrefixCount} cache prefix group(s)",
            removed);
    }
}
