using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Reports health based on whether background jobs have executed recently and
/// successfully.
///
/// <para>
/// <strong>Status semantics:</strong>
/// <list type="table">
///   <listheader>
///     <term>Status</term>
///     <description>Condition</description>
///   </listheader>
///   <item>
///     <term><c>Healthy</c></term>
///     <description>
///       All jobs have run at least once AND the most-recent execution of every
///       job succeeded AND the last run was within
///       <c>2 × interval + buffer</c> (to allow for startup delays and brief
///       transient failures).
///     </description>
///   </item>
///   <item>
///     <term><c>Degraded</c></term>
///     <description>
///       One or more jobs have never run (e.g. application just started), OR a
///       job's last run was more than <c>2 × interval</c> ago.
///       This is the startup state and is expected until the initial delay
///       elapses.  Load balancers should NOT exclude the instance based on
///       <c>Degraded</c> alone.
///     </description>
///   </item>
///   <item>
///     <term><c>Unhealthy</c></term>
///     <description>
///       A job's most-recent execution failed AND it has not succeeded since.
///       This indicates an ongoing problem that requires investigation.
///     </description>
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Design note:</strong> the check never returns <c>Unhealthy</c> just
/// because a job has not run yet.  Returning <c>Unhealthy</c> on startup would
/// cause readiness probes to fail before the host has had a chance to run its
/// first tick, which is incorrect behaviour.
/// </para>
/// </summary>
public sealed class BackgroundJobsHealthCheck : IHealthCheck
{
    private static readonly string[] MonitoredJobs =
    [
        "CacheCleanup",
        "LowStockMonitoring",
    ];

    private readonly BackgroundJobStatusTracker _tracker;
    private readonly BackgroundJobSettings      _settings;

    public BackgroundJobsHealthCheck(
        BackgroundJobStatusTracker      tracker,
        IOptions<BackgroundJobSettings> settings)
    {
        _tracker  = tracker;
        _settings = settings.Value;
    }

    /// <inheritdoc/>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken  cancellationToken = default)
    {
        var statuses   = _tracker.GetAll();
        var now        = DateTimeOffset.UtcNow;
        var neverRun   = new List<string>();
        var overdue    = new List<string>();
        var failed     = new List<(string Job, string? Error)>();
        var allHealthy = true;

        foreach (var jobName in MonitoredJobs)
        {
            if (!statuses.TryGetValue(jobName, out var execution))
            {
                neverRun.Add(jobName);
                allHealthy = false;
                continue;
            }

            if (!execution.Succeeded)
            {
                failed.Add((jobName, execution.ErrorMessage));
                allHealthy = false;
                continue;
            }

            var maxInterval = GetMaxInterval(jobName);
            var staleness   = now - execution.ExecutedAt;

            if (staleness > maxInterval)
            {
                overdue.Add(jobName);
                allHealthy = false;
            }
        }

        if (allHealthy)
        {
            return Task.FromResult(HealthCheckResult.Healthy(
                "All background jobs are running on schedule"));
        }

        // Any job that has failed its most-recent execution → Unhealthy.
        if (failed.Count > 0)
        {
            var details = string.Join("; ", failed.Select(f =>
                $"{f.Job}: {f.Error ?? "unknown error"}"));

            return Task.FromResult(new HealthCheckResult(
                HealthStatus.Unhealthy,
                $"Background job(s) failed: {details}",
                data: BuildData(statuses)));
        }

        // Jobs that have never run or are overdue (likely still in initial delay) → Degraded.
        var degradedReasons = new List<string>();

        if (neverRun.Count > 0)
            degradedReasons.Add($"Not yet started: {string.Join(", ", neverRun)}");

        if (overdue.Count > 0)
            degradedReasons.Add($"Overdue: {string.Join(", ", overdue)}");

        return Task.FromResult(new HealthCheckResult(
            HealthStatus.Degraded,
            string.Join(". ", degradedReasons),
            data: BuildData(statuses)));
    }

    /// <summary>
    /// Returns the maximum acceptable staleness for a given job, expressed as
    /// <c>2 × configured interval + 60 s buffer</c>.  This allows for missed
    /// ticks caused by brief transient failures without immediately reporting
    /// the job as overdue.
    /// </summary>
    private TimeSpan GetMaxInterval(string jobName) => jobName switch
    {
        "CacheCleanup"       => _settings.CacheCleanupInterval  * 2 + TimeSpan.FromSeconds(60),
        "LowStockMonitoring" => _settings.LowStockCheckInterval * 2 + TimeSpan.FromSeconds(60),
        _                    => TimeSpan.FromMinutes(120),
    };

    private static IReadOnlyDictionary<string, object> BuildData(
        IReadOnlyDictionary<string, BackgroundJobExecution> statuses)
    {
        return statuses.ToDictionary(
            kvp => kvp.Key,
            kvp => (object)new
            {
                lastRun  = kvp.Value.ExecutedAt,
                success  = kvp.Value.Succeeded,
                error    = kvp.Value.ErrorMessage,
            });
    }
}
