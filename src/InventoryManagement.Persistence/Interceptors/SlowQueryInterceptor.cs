using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace InventoryManagement.Persistence.Interceptors;

/// <summary>
/// EF Core <see cref="DbCommandInterceptor"/> that tags the active OpenTelemetry
/// span with <c>db.slow_query = true</c> and <c>db.duration_ms</c> when a SQL
/// command's execution time exceeds the configured threshold.
///
/// <para>
/// Registered as a singleton in the DI container (Persistence layer) and injected
/// into <see cref="Contexts.ApplicationDbContext"/> via the
/// <c>(IServiceProvider sp, DbContextOptionsBuilder options)</c> overload of
/// <c>AddDbContext</c>. Infrastructure registers it as <see cref="IInterceptor"/>
/// so it is automatically resolved without Persistence needing to know the
/// concrete type.
/// </para>
///
/// <para>
/// <strong>How slow-query detection integrates with OTel spans:</strong><br/>
/// The OTel EF Core instrumentation hooks into EF Core's <c>DiagnosticSource</c>
/// to create a child span for each DB command. That span is the active
/// <see cref="Activity.Current"/> while the command executes.
/// <c>CommandExecuted</c> interceptors are called before the
/// <c>DiagnosticSource</c> fires its <em>completed</em> event, so the span is
/// still open — meaning <see cref="Activity.Current"/> here is the individual
/// DB command span, and the <c>db.slow_query</c> tag is attached to exactly
/// the right span in the trace.
/// </para>
///
/// <para>
/// <strong>Threshold configuration</strong> — <c>appsettings.json</c>:
/// <code>
/// "Observability": {
///   "SlowQueryThresholdMs": 1000
/// }
/// </code>
/// Set to <c>0</c> to disable slow-query tagging entirely.
/// </para>
/// </summary>
public sealed class SlowQueryInterceptor : DbCommandInterceptor
{
    private readonly long _thresholdTicks;

    private const string ConfigPath = "Observability:SlowQueryThresholdMs";
    private const int DefaultThresholdMs = 1000;

    public SlowQueryInterceptor(IConfiguration configuration)
    {
        // Use the string indexer (available in IConfiguration.Abstractions) rather
        // than GetValue<T> (requires Microsoft.Extensions.Configuration.Binder).
        var ms = int.TryParse(configuration[ConfigPath], out var parsed)
            ? parsed
            : DefaultThresholdMs;

        _thresholdTicks = ms > 0
            ? TimeSpan.FromMilliseconds(ms).Ticks
            : long.MaxValue; // 0 → disabled
    }

    // ── SELECT queries ────────────────────────────────────────────────────────

    public override DbDataReader ReaderExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result)
    {
        TagIfSlow(eventData.Duration);
        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        TagIfSlow(eventData.Duration);
        return new ValueTask<DbDataReader>(result);
    }

    // ── INSERT / UPDATE / DELETE queries ─────────────────────────────────────

    public override int NonQueryExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result)
    {
        TagIfSlow(eventData.Duration);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        TagIfSlow(eventData.Duration);
        return new ValueTask<int>(result);
    }

    // ── Scalar queries ────────────────────────────────────────────────────────

    public override object? ScalarExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result)
    {
        TagIfSlow(eventData.Duration);
        return result;
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default)
    {
        TagIfSlow(eventData.Duration);
        return new ValueTask<object?>(result);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void TagIfSlow(TimeSpan duration)
    {
        if (duration.Ticks < _thresholdTicks) return;

        var activity = Activity.Current;
        if (activity is null) return;

        // Tag the current span (the OTel EF Core DB command span).
        // These tags are searchable in Jaeger, Grafana Tempo, and Honeycomb.
        activity.SetTag("db.slow_query",   true);
        activity.SetTag("db.duration_ms",  (long)duration.TotalMilliseconds);
    }
}
