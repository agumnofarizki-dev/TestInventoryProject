namespace InventoryManagement.API.RateLimiting;

/// <summary>
/// Strongly-typed settings bound from the <c>"RateLimiting"</c> section of
/// <c>appsettings.json</c>.  Each named property corresponds directly to a
/// policy defined in <see cref="RateLimitPolicies"/>.
///
/// <para>
/// Defaults are set inline so the application starts correctly even if the
/// <c>RateLimiting</c> section is absent from configuration (e.g. during local
/// development).
/// </para>
///
/// <para>
/// Set <c>Enabled: false</c> to swap every policy for a no-op limiter.  This is
/// used in the <c>Testing</c> environment so that integration tests are not
/// rejected by their own requests.
/// </para>
///
/// <para>Example <c>appsettings.json</c> fragment:</para>
/// <code>
/// "RateLimiting": {
///   "Enabled": true,
///   "Default":   { "PermitLimit": 60,  "WindowSeconds": 60,  "QueueLimit": 2 },
///   "ReadOnly":  { "PermitLimit": 100, "WindowSeconds": 60,  "QueueLimit": 5, "SegmentsPerWindow": 4 },
///   "Write":     { "PermitLimit": 30,  "WindowSeconds": 60,  "QueueLimit": 2 },
///   "Search":    { "PermitLimit": 20,  "WindowSeconds": 30,  "QueueLimit": 2, "SegmentsPerWindow": 3 },
///   "Authentication": { "PermitLimit": 10, "WindowSeconds": 900, "QueueLimit": 0 },
///   "Internal":  { "PermitLimit": 300, "WindowSeconds": 60,  "QueueLimit": 0 }
/// }
/// </code>
/// </summary>
public sealed class RateLimitSettings
{
    /// <summary>The configuration section key.</summary>
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// When <c>false</c>, every policy is replaced with a no-op limiter that
    /// always grants requests.  Use in <c>appsettings.Testing.json</c>.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Settings for the <c>default</c> catch-all policy (Fixed Window).</summary>
    public PolicySettings Default { get; init; } = new()
    {
        PermitLimit       = 60,
        WindowSeconds     = 60,
        QueueLimit        = 2,
        SegmentsPerWindow = 4,
    };

    /// <summary>
    /// Settings for the <c>read-only</c> policy applied to GET endpoints
    /// (Sliding Window).
    /// </summary>
    public PolicySettings ReadOnly { get; init; } = new()
    {
        PermitLimit       = 100,
        WindowSeconds     = 60,
        QueueLimit        = 5,
        SegmentsPerWindow = 4,
    };

    /// <summary>
    /// Settings for the <c>write</c> policy applied to POST/PUT/DELETE endpoints
    /// (Fixed Window).
    /// </summary>
    public PolicySettings Write { get; init; } = new()
    {
        PermitLimit       = 30,
        WindowSeconds     = 60,
        QueueLimit        = 2,
        SegmentsPerWindow = 4,
    };

    /// <summary>
    /// Settings for the <c>search</c> policy applied to full-text search endpoints
    /// (Sliding Window).
    /// </summary>
    public PolicySettings Search { get; init; } = new()
    {
        PermitLimit       = 20,
        WindowSeconds     = 30,
        QueueLimit        = 2,
        SegmentsPerWindow = 3,
    };

    /// <summary>
    /// Settings for the <c>authentication</c> policy (Fixed Window, anti-brute-force).
    /// </summary>
    public PolicySettings Authentication { get; init; } = new()
    {
        PermitLimit       = 10,
        WindowSeconds     = 900,    // 15 minutes
        QueueLimit        = 0,      // reject immediately
        SegmentsPerWindow = 4,
    };

    /// <summary>
    /// Settings for the <c>internal</c> policy applied to health-check endpoints
    /// (Fixed Window, generous limit).
    /// </summary>
    public PolicySettings Internal { get; init; } = new()
    {
        PermitLimit       = 300,
        WindowSeconds     = 60,
        QueueLimit        = 0,
        SegmentsPerWindow = 4,
    };
}

/// <summary>
/// Per-policy configuration parameters.  Fields that are not relevant to a given
/// algorithm (e.g. <see cref="SegmentsPerWindow"/> for Fixed Window) are stored
/// but ignored at registration time.
/// </summary>
public sealed class PolicySettings
{
    /// <summary>Maximum number of requests permitted within the window.</summary>
    public int PermitLimit { get; init; } = 60;

    /// <summary>Duration of the rate-limit window in seconds.</summary>
    public int WindowSeconds { get; init; } = 60;

    /// <summary>
    /// Maximum number of requests that may be queued when the limit is reached.
    /// Queued requests are held until capacity is available or the request is
    /// abandoned.  Set to <c>0</c> to reject excess requests immediately.
    /// </summary>
    public int QueueLimit { get; init; } = 2;

    /// <summary>
    /// Number of segments the window is divided into for Sliding Window policies.
    /// A higher value produces a smoother rate of acceptance at the cost of
    /// slightly more memory.  Ignored by Fixed Window policies.  Minimum: 2.
    /// </summary>
    public int SegmentsPerWindow { get; init; } = 4;
}
