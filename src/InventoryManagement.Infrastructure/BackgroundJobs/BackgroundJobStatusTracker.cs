using System.Collections.Concurrent;

namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Thread-safe, singleton store of the most-recent execution outcome for every
/// registered background job.  Injected into:
/// <list type="bullet">
///   <item><see cref="BackgroundJobBase"/> — writes after each tick.</item>
///   <item><see cref="BackgroundJobsHealthCheck"/> — reads to report freshness.</item>
/// </list>
///
/// <para>
/// Design intent: keep this class minimal.  It stores only what the health
/// check needs (last execution time, success flag, optional error message) and
/// nothing more.  Prometheus or OTel metrics carry richer telemetry.
/// </para>
/// </summary>
public sealed class BackgroundJobStatusTracker
{
    private readonly ConcurrentDictionary<string, BackgroundJobExecution> _statuses = new();

    /// <summary>
    /// Records the outcome of a single job execution.
    /// </summary>
    /// <param name="jobName">The <see cref="BackgroundJobBase.JobName"/> value.</param>
    /// <param name="succeeded"><c>true</c> if <c>ExecuteJobAsync</c> completed without exception.</param>
    /// <param name="errorMessage">Exception message when <paramref name="succeeded"/> is <c>false</c>.</param>
    public void Record(string jobName, bool succeeded, string? errorMessage = null)
    {
        _statuses[jobName] = new BackgroundJobExecution(
            ExecutedAt:    DateTimeOffset.UtcNow,
            Succeeded:     succeeded,
            ErrorMessage:  succeeded ? null : errorMessage);
    }

    /// <summary>
    /// Returns a snapshot of all recorded execution outcomes, keyed by job name.
    /// </summary>
    public IReadOnlyDictionary<string, BackgroundJobExecution> GetAll()
        => _statuses;

    /// <summary>
    /// Returns the most-recent execution record for a job, or <c>null</c> if
    /// the job has never executed.
    /// </summary>
    public BackgroundJobExecution? GetLatest(string jobName)
        => _statuses.TryGetValue(jobName, out var execution) ? execution : null;
}

/// <summary>
/// Immutable snapshot of a single background job execution outcome.
/// </summary>
/// <param name="ExecutedAt">UTC timestamp of when the execution ended.</param>
/// <param name="Succeeded">Whether <c>ExecuteJobAsync</c> completed without exception.</param>
/// <param name="ErrorMessage">Exception message on failure; <c>null</c> on success.</param>
public sealed record BackgroundJobExecution(
    DateTimeOffset ExecutedAt,
    bool           Succeeded,
    string?        ErrorMessage);
