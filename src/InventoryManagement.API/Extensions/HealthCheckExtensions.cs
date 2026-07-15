using InventoryManagement.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InventoryManagement.API.Extensions;

/// <summary>
/// Registers ASP.NET Core Health Check services.
///
/// <para>
/// Three endpoints are exposed by <see cref="ApplicationBuilderExtensions"/>:
/// <list type="bullet">
///   <item><c>GET /health</c>       — all registered checks (overall health).</item>
///   <item><c>GET /health/live</c>  — liveness probe: only the <c>self</c> check,
///         no I/O, confirms the process is responding.</item>
///   <item><c>GET /health/ready</c> — readiness probe: PostgreSQL and Redis checks,
///         confirms the service can handle production traffic.</item>
/// </list>
/// </para>
///
/// <para>
/// Tags drive endpoint routing:
/// <list type="table">
///   <listheader><term>Tag</term><description>Included in</description></listheader>
///   <item><term><c>live</c></term>    <description><c>/health/live</c></description></item>
///   <item><term><c>ready</c></term>   <description><c>/health/ready</c></description></item>
/// </list>
/// Every check also appears in <c>/health</c> (no predicate filter).
/// </para>
///
/// <para>
/// Additional health checks (external APIs, message brokers, disk space) are
/// added here as new infrastructure dependencies are introduced.
/// </para>
/// </summary>
public static class HealthCheckExtensions
{
    public static IServiceCollection AddHealthChecksExtension(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddHealthChecks()

            // ── Self ──────────────────────────────────────────────────────────
            // Trivially healthy — only confirms the process is responding.
            // No I/O. Tagged "live" so it appears exclusively in /health/live.
            .AddCheck(
                name:   "self",
                check:  () => HealthCheckResult.Healthy("Application process is running."),
                tags:   ["live"])

            // ── PostgreSQL ────────────────────────────────────────────────────
            // Opens a connection and executes a lightweight query.
            // Connection string is read from configuration — never hardcoded.
            // Tagged "ready" so it appears in /health/ready.
            .AddNpgSql(
                connectionString: configuration.GetConnectionString("DefaultConnection")
                    ?? throw new InvalidOperationException(
                        "Connection string 'DefaultConnection' is not configured."),
                name:          "postgresql",
                failureStatus: HealthStatus.Unhealthy,
                tags:          ["database", "postgresql", "ready"])

            // ── Redis ─────────────────────────────────────────────────────────
            // Pings the Redis server to verify the cache is reachable.
            // Connection string is read from configuration — never hardcoded.
            // Tagged "ready" so it appears in /health/ready.
            .AddRedis(
                redisConnectionString: configuration["Redis:ConnectionString"]
                    ?? throw new InvalidOperationException(
                        "Redis connection string 'Redis:ConnectionString' is not configured."),
                name:          "redis",
                failureStatus: HealthStatus.Unhealthy,
                tags:          ["cache", "redis", "ready"])

            // ── Background Jobs ───────────────────────────────────────────────
            // Reports whether background jobs (CacheCleanup, LowStockMonitoring)
            // are running on schedule.  Returns Degraded on startup (jobs have
            // not yet had a chance to run) and Unhealthy only when a job has
            // failed its most-recent execution.  Tagged "background-jobs" so
            // it can be filtered independently of the readiness probe.
            .AddCheck<BackgroundJobsHealthCheck>(
                name:          "background-jobs",
                failureStatus: HealthStatus.Degraded,
                tags:          ["background-jobs"]);

        return services;
    }
}

