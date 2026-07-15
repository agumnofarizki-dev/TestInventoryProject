namespace InventoryManagement.Application.Common;

/// <summary>
/// Identifies the TTL bucket a cached query belongs to.
///
/// <para>
/// Each policy maps to a named expiration window in <see cref="CacheOptions"/>,
/// which is configured via <c>appsettings.json</c>. Choosing a policy in the
/// query record rather than a raw <see cref="TimeSpan"/> keeps TTL values in one
/// place (configuration) and prevents the same "5 minutes" from being hardcoded
/// across many query files.
/// </para>
///
/// <para>
/// Policy guidance:
/// <list type="table">
///   <listheader><term>Policy</term><description>Intended use</description></listheader>
///   <item><term>Default</term><description>Catch-all; use for anything not covered below.</description></item>
///   <item><term>Dashboard</term><description>Short-lived widgets that reflect near-real-time inventory state.</description></item>
///   <item><term>MasterData</term><description>Rarely-changing reference data: categories, suppliers.</description></item>
///   <item><term>Product</term><description>Product queries; invalidated on every product mutation.</description></item>
///   <item><term>Inventory</term><description>Transaction-level queries; short TTL, high churn.</description></item>
/// </list>
/// </para>
/// </summary>
public enum CacheExpirationPolicy
{
    /// <summary>Falls back to <see cref="CacheOptions.DefaultExpiration"/>.</summary>
    Default,

    /// <summary>Maps to <see cref="CacheOptions.DashboardExpiration"/> (e.g. 5 min).</summary>
    Dashboard,

    /// <summary>Maps to <see cref="CacheOptions.MasterDataExpiration"/> (e.g. 60 min).</summary>
    MasterData,

    /// <summary>Maps to <see cref="CacheOptions.ProductExpiration"/> (e.g. 10 min).</summary>
    Product,

    /// <summary>Maps to <see cref="CacheOptions.InventoryExpiration"/> (e.g. 5 min).</summary>
    Inventory
}
