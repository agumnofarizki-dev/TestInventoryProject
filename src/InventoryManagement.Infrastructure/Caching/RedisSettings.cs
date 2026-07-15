namespace InventoryManagement.Infrastructure.Caching;

/// <summary>
/// Strongly-typed options bound from the <c>"Redis"</c> section of
/// <c>appsettings.json</c>.
///
/// <para>
/// Example configuration:
/// <code>
/// "Redis": {
///   "ConnectionString": "localhost:6379",
///   "InstanceName": "InventoryManagement:",
///   "DefaultAbsoluteExpirationMinutes": 60,
///   "DefaultSlidingExpirationMinutes": 20,
///   "ConnectRetry": 3,
///   "ConnectTimeout": 5000,
///   "SyncTimeout": 1000,
///   "Ssl": false
/// }
/// </code>
/// </para>
/// </summary>
public sealed class RedisSettings
{
    /// <summary>Configuration section key used with <c>IConfiguration.GetSection()</c>.</summary>
    public const string SectionName = "Redis";

    /// <summary>
    /// Redis connection string in StackExchange.Redis format.
    /// Examples:
    /// <list type="bullet">
    ///   <item><c>localhost:6379</c> — single local instance.</item>
    ///   <item><c>redis-host:6379,password=secret,ssl=true</c> — cloud instance with TLS.</item>
    ///   <item><c>host1:6379,host2:6379</c> — clustered/replica setup.</item>
    /// </list>
    /// </summary>
    public string ConnectionString { get; init; } = "localhost:6379";

    /// <summary>
    /// Key prefix applied by <c>IDistributedCache</c> to every Redis key.
    /// Prevents collisions when multiple services share one Redis cluster.
    /// Recommended format: <c>"{AppName}:"</c> (trailing colon is conventional).
    /// </summary>
    public string InstanceName { get; init; } = "InventoryManagement:";

    /// <summary>
    /// Default absolute expiration applied when no TTL is passed to
    /// <see cref="ICacheService.SetAsync{T}"/>. Defaults to 60 minutes.
    /// </summary>
    public int DefaultAbsoluteExpirationMinutes { get; init; } = 60;

    /// <summary>
    /// Default sliding expiration. Resets the TTL on each cache hit.
    /// Set to <c>0</c> to disable sliding expiration (pure absolute TTL).
    /// Defaults to 20 minutes.
    /// </summary>
    public int DefaultSlidingExpirationMinutes { get; init; } = 20;

    /// <summary>
    /// Number of times StackExchange.Redis retries a failed connection attempt
    /// before throwing. Defaults to 3. Increase in unstable network environments.
    /// </summary>
    public int ConnectRetry { get; init; } = 3;

    /// <summary>
    /// Milliseconds to wait while establishing a connection.
    /// Defaults to 5000 ms. Lower values surface connectivity issues faster
    /// at the cost of more transient failures during brief network hiccups.
    /// </summary>
    public int ConnectTimeout { get; init; } = 5000;

    /// <summary>
    /// Milliseconds to wait for synchronous Redis commands to complete.
    /// Defaults to 1000 ms. Increase for Redis instances under heavy load.
    /// </summary>
    public int SyncTimeout { get; init; } = 1000;

    /// <summary>
    /// Whether to require SSL/TLS for the connection.
    /// Must be <c>true</c> in any cloud or cross-network deployment.
    /// Defaults to <c>false</c> for local development convenience.
    /// </summary>
    public bool Ssl { get; init; } = false;
}
