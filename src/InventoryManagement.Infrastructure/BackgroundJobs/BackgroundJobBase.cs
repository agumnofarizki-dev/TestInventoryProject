using System.Diagnostics;
using InventoryManagement.Application.Common.Observability;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Infrastructure.BackgroundJobs;

/// <summary>
/// Abstract base class for all periodic background jobs.
///
/// <para>
/// Derived classes implement only the business logic via
/// <see cref="ExecuteJobAsync"/>.  This base class handles the surrounding
/// concerns that every background job must have:
/// <list type="bullet">
///   <item>
///     <strong>Interval loop</strong> — waits <see cref="Interval"/> between
///     executions using <c>Task.Delay</c> with the cancellation token, so the
///     host can stop the job cleanly without waiting for the full interval.
///   </item>
///   <item>
///     <strong>Initial delay</strong> — waits <see cref="InitialDelay"/> before
///     the first execution so that the host has fully started (database
///     migrations completed, Redis connected, etc.).
///   </item>
///   <item>
///     <strong>OpenTelemetry tracing</strong> — wraps each execution in a span
///     using <see cref="Telemetry.ActivitySource"/>, matching the convention
///     used by <c>TelemetryBehavior</c> for MediatR requests.
///   </item>
///   <item>
///     <strong>Structured logging</strong> — logs job start, completion,
///     elapsed time, and any unhandled exception using <c>ILogger&lt;T&gt;</c>.
///   </item>
///   <item>
///     <strong>Exception isolation</strong> — any exception thrown from
///     <see cref="ExecuteJobAsync"/> is caught and logged; the loop continues
///     so a transient failure in one iteration does not stop the job forever.
///   </item>
///   <item>
///     <strong>Cancellation awareness</strong> — <see cref="OperationCanceledException"/>
///     caused by the stopping token exits the loop cleanly without logging an error.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Status tracking:</strong> after each execution (success or failure)
/// the base class calls <see cref="BackgroundJobStatusTracker.Record"/> so that
/// the <see cref="BackgroundJobsHealthCheck"/> can report job freshness without
/// coupling to any particular job implementation.
/// </para>
/// </summary>
public abstract class BackgroundJobBase : BackgroundService
{
    private readonly BackgroundJobStatusTracker _statusTracker;

    /// <summary>Display name used in log messages and OTel span names.</summary>
    protected abstract string JobName { get; }

    /// <summary>How long to wait between successive executions.</summary>
    protected abstract TimeSpan Interval { get; }

    /// <summary>How long to wait before the first execution after startup.</summary>
    protected virtual TimeSpan InitialDelay => TimeSpan.FromSeconds(15);

    /// <summary>Logger for the concrete derived class.</summary>
    protected abstract ILogger Logger { get; }

    /// <summary>
    /// Initialises the base class with shared infrastructure services.
    /// </summary>
    protected BackgroundJobBase(BackgroundJobStatusTracker statusTracker)
    {
        _statusTracker = statusTracker;
    }

    /// <summary>
    /// Executes the job logic for a single tick.
    /// Called once per <see cref="Interval"/>; all exceptions are caught by
    /// the base class.
    /// </summary>
    protected abstract Task ExecuteJobAsync(CancellationToken cancellationToken);

    /// <inheritdoc/>
    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Logger.LogInformation("{JobName} background job registered, waiting {InitialDelay}s before first run",
            JobName, (int)InitialDelay.TotalSeconds);

        // Yield immediately so host startup is not delayed by the initial wait.
        await Task.Yield();

        try
        {
            await Task.Delay(InitialDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return; // Host stopping before first execution — clean exit
        }

        Logger.LogInformation("{JobName} background job starting", JobName);

        while (!stoppingToken.IsCancellationRequested)
        {
            var startTimestamp = Stopwatch.GetTimestamp();

            // Each execution gets its own OTel span, consistent with the
            // convention used by TelemetryBehavior for MediatR requests.
            using var activity = Telemetry.ActivitySource.StartActivity(
                $"BackgroundJob.{JobName}",
                ActivityKind.Internal);

            activity?.SetTag("job.name",     JobName);
            activity?.SetTag("job.interval", (int)Interval.TotalSeconds);

            try
            {
                Logger.LogInformation("{JobName} execution started", JobName);

                await ExecuteJobAsync(stoppingToken);

                var elapsedMs = GetElapsedMs(startTimestamp);

                Logger.LogInformation(
                    "{JobName} execution completed in {ElapsedMs}ms",
                    JobName, elapsedMs);

                activity?.SetStatus(ActivityStatusCode.Ok);
                activity?.SetTag("job.elapsed_ms", elapsedMs);

                _statusTracker.Record(JobName, succeeded: true);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown — do not log as an error.
                activity?.SetStatus(ActivityStatusCode.Ok, "Cancelled by host shutdown");
                break;
            }
            catch (Exception ex)
            {
                var elapsedMs = GetElapsedMs(startTimestamp);

                Logger.LogError(ex,
                    "{JobName} execution failed after {ElapsedMs}ms: {ErrorMessage}",
                    JobName, elapsedMs, ex.Message);

                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                activity?.SetTag("job.elapsed_ms",    elapsedMs);
                activity?.SetTag("exception.type",    ex.GetType().Name);
                activity?.SetTag("exception.message", ex.Message);

                _statusTracker.Record(JobName, succeeded: false, ex.Message);

                // Continue the loop — a transient failure should not stop the job permanently.
            }

            // Wait for the next tick, or exit if cancellation fires during the wait.
            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Logger.LogInformation("{JobName} background job stopped", JobName);
    }

    private static long GetElapsedMs(long startTimestamp) =>
        (long)Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
}
