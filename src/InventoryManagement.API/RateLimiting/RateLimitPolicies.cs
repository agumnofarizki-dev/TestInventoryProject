namespace InventoryManagement.API.RateLimiting;

/// <summary>
/// Named rate-limiting policy identifiers used as keys when registering policies
/// in <see cref="Extensions.RateLimitingExtensions"/> and when applying the
/// <c>[EnableRateLimiting]</c> attribute to controllers and actions.
///
/// <para>
/// Using constants prevents typos and allows renaming policies without hunting
/// through all controller files.
/// </para>
/// </summary>
public static class RateLimitPolicies
{
    /// <summary>
    /// Catch-all policy applied to any endpoint that does not have a more specific
    /// policy. 60 requests per minute per client (Fixed Window).
    /// </summary>
    public const string Default = "default";

    /// <summary>
    /// Applied to all read-only (GET) endpoints.
    /// 100 requests per minute per client (Sliding Window — avoids burst at
    /// window boundary, smoothing GET traffic from polling clients).
    /// </summary>
    public const string ReadOnly = "read-only";

    /// <summary>
    /// Applied to state-mutating endpoints (POST, PUT, DELETE).
    /// 30 requests per minute per client (Fixed Window — strict, predictable
    /// limit for write operations that can trigger expensive side effects such
    /// as cache invalidation and audit writes).
    /// </summary>
    public const string Write = "write";

    /// <summary>
    /// Applied to full-text search endpoints.
    /// 20 requests per 30 seconds per client (Sliding Window — search queries
    /// are typically CPU-intensive; the shorter window curbs sustained abuse
    /// while allowing short bursts from interactive users).
    /// </summary>
    public const string Search = "search";

    /// <summary>
    /// Applied to authentication endpoints (login, token refresh).
    /// 10 requests per 15 minutes per client (Fixed Window — strict limit to
    /// deter brute-force and credential-stuffing attacks; no queuing so
    /// rejected requests receive an immediate 429 response).
    /// </summary>
    public const string Authentication = "authentication";

    /// <summary>
    /// Applied to internal infrastructure endpoints (health checks, metrics).
    /// 300 requests per minute per client (Fixed Window — generous limit for
    /// Kubernetes liveness/readiness probes and monitoring dashboards;
    /// no queuing to avoid probe timeouts).
    /// </summary>
    public const string Internal = "internal";

    /// <summary>All registered policy names — used to enumerate policies when
    /// disabling rate limiting in test environments.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Default,
        ReadOnly,
        Write,
        Search,
        Authentication,
        Internal,
    ];
}
