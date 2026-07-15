namespace InventoryManagement.Application.Common;

/// <summary>
/// TTL configuration for the caching layer, bound from the <c>"Cache"</c>
/// section of <c>appsettings.json</c>.
///
/// <para>
/// Each named expiration corresponds to a <see cref="CacheExpirationPolicy"/>
/// value. Keeping TTLs in configuration (rather than hardcoded in query records)
/// means operators can tune cache lifetimes per environment — shorter for
/// production with high write throughput, longer for staging / read-heavy
/// deployments — without a code change.
/// </para>
///
/// <para>
/// Example <c>appsettings.json</c>:
/// <code>
/// "Cache": {
///   "DefaultExpiration":    "01:00:00",
///   "DashboardExpiration":  "00:05:00",
///   "MasterDataExpiration": "01:00:00",
///   "ProductExpiration":    "00:10:00",
///   "InventoryExpiration":  "00:05:00"
/// }
/// </code>
/// </para>
/// </summary>
public sealed class CacheOptions
{
    /// <summary>Configuration section key used with <c>IConfiguration.GetSection()</c>.</summary>
    public const string SectionName = "Cache";

    /// <summary>
    /// Fallback TTL for any query that specifies <see cref="CacheExpirationPolicy.Default"/>
    /// or a policy with no explicit mapping. Defaults to 60 minutes.
    /// </summary>
    public TimeSpan DefaultExpiration { get; init; } = TimeSpan.FromMinutes(60);

    /// <summary>
    /// TTL for dashboard widgets (summary counts, low-stock lists).
    /// Short because dashboards reflect near-real-time inventory state.
    /// Defaults to 5 minutes.
    /// </summary>
    public TimeSpan DashboardExpiration { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// TTL for rarely-changing reference data: categories, suppliers.
    /// Long because these entities change infrequently.
    /// Defaults to 60 minutes.
    /// </summary>
    public TimeSpan MasterDataExpiration { get; init; } = TimeSpan.FromMinutes(60);

    /// <summary>
    /// TTL for product queries (single product and paged lists).
    /// Invalidated eagerly on every Create / Update / Delete, so the TTL
    /// acts as a safety net rather than the primary freshness mechanism.
    /// Defaults to 10 minutes.
    /// </summary>
    public TimeSpan ProductExpiration { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// TTL for inventory transaction queries.
    /// Short because inventory levels change frequently.
    /// Defaults to 5 minutes.
    /// </summary>
    public TimeSpan InventoryExpiration { get; init; } = TimeSpan.FromMinutes(5);

    // ── Resolver ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the <see cref="TimeSpan"/> that corresponds to
    /// <paramref name="policy"/>.
    /// </summary>
    public TimeSpan Resolve(CacheExpirationPolicy policy) => policy switch
    {
        CacheExpirationPolicy.Dashboard  => DashboardExpiration,
        CacheExpirationPolicy.MasterData => MasterDataExpiration,
        CacheExpirationPolicy.Product    => ProductExpiration,
        CacheExpirationPolicy.Inventory  => InventoryExpiration,
        _                                => DefaultExpiration
    };
}
