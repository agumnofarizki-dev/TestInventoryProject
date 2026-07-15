namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Strongly-typed settings for all background jobs, bound from the
/// <c>"BackgroundJobs"</c> configuration section.
///
/// <para>
/// Example <c>appsettings.json</c> fragment:
/// <code>
/// "BackgroundJobs": {
///   "CacheCleanupIntervalMinutes":  60,
///   "LowStockCheckIntervalMinutes": 30,
///   "InitialDelaySeconds":          15
/// }
/// </code>
/// </para>
///
/// <para>
/// <strong>Initial delay:</strong> both jobs wait <see cref="InitialDelaySeconds"/>
/// after application startup before their first execution.  This prevents
/// premature database or Redis access when the host has not yet fully
/// initialised (e.g. EF migrations are still running, Redis is reconnecting).
/// </para>
/// </summary>
public sealed class BackgroundJobSettings
{
    /// <summary>Configuration section key.</summary>
    public const string SectionName = "BackgroundJobs";

    /// <summary>
    /// Interval between consecutive cache-cleanup executions in minutes.
    /// Defaults to 60 minutes if not configured.
    /// </summary>
    public int CacheCleanupIntervalMinutes { get; init; } = 60;

    /// <summary>
    /// Interval between consecutive low-stock checks in minutes.
    /// Defaults to 30 minutes if not configured.
    /// </summary>
    public int LowStockCheckIntervalMinutes { get; init; } = 30;

    /// <summary>
    /// How many seconds to wait after startup before executing any background job
    /// for the first time.  Defaults to 15 seconds.
    /// </summary>
    public int InitialDelaySeconds { get; init; } = 15;

    // ── Derived helpers ────────────────────────────────────────────────────────

    /// <inheritdoc cref="CacheCleanupIntervalMinutes"/>
    public TimeSpan CacheCleanupInterval =>
        TimeSpan.FromMinutes(CacheCleanupIntervalMinutes);

    /// <inheritdoc cref="LowStockCheckIntervalMinutes"/>
    public TimeSpan LowStockCheckInterval =>
        TimeSpan.FromMinutes(LowStockCheckIntervalMinutes);

    /// <inheritdoc cref="InitialDelaySeconds"/>
    public TimeSpan InitialDelay =>
        TimeSpan.FromSeconds(InitialDelaySeconds);
}
