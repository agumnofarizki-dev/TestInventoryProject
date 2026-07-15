using System.Diagnostics;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using MediatR;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that records OTel histogram measurements for every
/// command and query, enabling aggregate latency analysis (P50 / P95 / P99).
///
/// <para>
/// <strong>Pipeline position:</strong><br/>
///   UnhandledExceptionBehavior
///   → TelemetryBehavior
///   → <strong>MetricsBehavior</strong>
///   → LoggingBehavior
///   → PerformanceBehavior
///   → AuthorizationBehavior
///   → ValidationBehavior
///   → CachingBehavior
///   → Handler
/// </para>
///
/// <para>
/// Placed third — after <c>TelemetryBehavior</c> so it shares the same duration
/// scope as the distributed trace span, and before <c>CachingBehavior</c> so
/// cache hits are counted as fast queries (P95 improves visibly when the cache
/// is warm).
/// </para>
///
/// <para>
/// <strong>What is recorded:</strong>
/// <list type="bullet">
///   <item>Commands → <see cref="AppMetrics.CommandDuration"/> with tag
///   <c>mediator.request_name</c></item>
///   <item>Queries → <see cref="AppMetrics.QueryDuration"/> with tag
///   <c>mediator.request_name</c></item>
///   <item>Plain <see cref="MediatR.IRequest{TResponse}"/> (neither) → skipped</item>
/// </list>
/// Duration is always recorded via a <see langword="finally"/> block, so both
/// successful and failed requests contribute to the distribution.
/// </para>
///
/// <para>
/// <strong>Performance notes:</strong> <see cref="RequestName"/> and
/// <see cref="RequestCategory"/> are static fields computed once per generic
/// specialisation. The timing uses <see cref="Stopwatch.GetTimestamp()"/> to
/// avoid any heap allocation on the hot path.
/// </para>
/// </summary>
public sealed class MetricsBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    // ── Static fields — computed once per TRequest generic specialisation ─────

    /// <summary>Short class name used as a metric tag, e.g. <c>"GetProductByIdQuery"</c>.</summary>
    private static readonly string RequestName = typeof(TRequest).Name;

    /// <summary><c>"Command"</c>, <c>"Query"</c>, or <c>"Request"</c>.</summary>
    private static readonly string RequestCategory = ResolveCategory(typeof(TRequest));

    // ── IPipelineBehavior implementation ──────────────────────────────────────

    public async Task<TResponse> Handle(
        TRequest                          request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken                 cancellationToken)
    {
        // Plain IRequest<T> types (neither ICommand nor IQuery) are not business
        // commands or queries — skip metric recording for them.
        if (RequestCategory == "Request")
            return await next(cancellationToken);

        var timestamp = Stopwatch.GetTimestamp();
        try
        {
            return await next(cancellationToken);
        }
        finally
        {
            var elapsedMs = (double)Stopwatch.GetElapsedTime(timestamp).TotalMilliseconds;

            var histogram = RequestCategory == "Command"
                ? AppMetrics.CommandDuration
                : AppMetrics.QueryDuration;

            histogram.Record(
                elapsedMs,
                new KeyValuePair<string, object?>("mediator.request_name", RequestName));
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Determines whether <paramref name="type"/> is an <see cref="ICommand"/>,
    /// <c>ICommand&lt;T&gt;</c>, or <c>IQuery&lt;T&gt;</c> and returns the
    /// corresponding category string. Falls back to <c>"Request"</c> for any
    /// plain <see cref="MediatR.IRequest{TResponse}"/> type.
    ///
    /// <para>Called at static-field initialisation time — once per generic
    /// specialisation, never on the request hot path.</para>
    /// </summary>
    private static string ResolveCategory(Type type)
    {
        if (typeof(ICommand).IsAssignableFrom(type))
            return "Command";

        foreach (var iface in type.GetInterfaces())
        {
            if (!iface.IsGenericType) continue;

            var definition = iface.GetGenericTypeDefinition();

            if (definition == typeof(ICommand<>)) return "Command";
            if (definition == typeof(IQuery<>))   return "Query";
        }

        return "Request";
    }
}
