using System.Diagnostics;
using InventoryManagement.Application.Common;
using InventoryManagement.Application.Common.Observability;
using MediatR;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that creates an OpenTelemetry span for every
/// command and query, providing distributed-trace visibility into the
/// application's CQRS layer.
///
/// <para>
/// <strong>Pipeline position:</strong><br/>
///   UnhandledExceptionBehavior
///   → <strong>TelemetryBehavior</strong>
///   → LoggingBehavior
///   → PerformanceBehavior
///   → AuthorizationBehavior
///   → ValidationBehavior
///   → CachingBehavior
///   → Handler
/// </para>
///
/// <para>
/// Placed second so the span:
/// <list type="bullet">
///   <item>Is parented to the active ASP.NET Core request span (W3C context
///   propagated by OTel).</item>
///   <item>Covers the full inner pipeline — auth, validation, cache lookup,
///   and the handler itself — giving accurate wall-clock handler time.</item>
///   <item>Still allows <see cref="UnhandledExceptionBehavior{TRequest,TResponse}"/>
///   to perform its own error logging without interference.</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Responsibility boundary vs <see cref="LoggingBehavior{TRequest,TResponse}"/>:</strong>
/// <list type="table">
///   <listheader>
///     <term>Concern</term>
///     <description>Owned by</description>
///   </listheader>
///   <item>
///     <term>Structured <c>ILogger</c> logs</term>
///     <description><see cref="LoggingBehavior{TRequest,TResponse}"/> — console, log files, Seq</description>
///   </item>
///   <item>
///     <term>Distributed trace span</term>
///     <description><see cref="TelemetryBehavior{TRequest,TResponse}"/> — Jaeger, Grafana Tempo, Honeycomb</description>
///   </item>
///   <item>
///     <term>Performance thresholds / warnings</term>
///     <description><see cref="PerformanceBehavior{TRequest,TResponse}"/></description>
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Performance notes:</strong> <see cref="SpanName"/>,
/// <see cref="RequestName"/>, and <see cref="RequestCategory"/> are computed once
/// per generic specialisation (one static class instance per concrete
/// <typeparamref name="TRequest"/> in .NET). When no tracing subscriber is
/// attached, <see cref="ActivitySource.StartActivity"/> returns
/// <see langword="null"/> and the entire body is skipped with a single null
/// check — zero overhead on the hot path.
/// </para>
/// </summary>
public sealed class TelemetryBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    // ── Static fields — computed once per TRequest generic specialisation ─────

    /// <summary>Span name, e.g. <c>"MediatR GetProductByIdQuery"</c>.</summary>
    private static readonly string SpanName = $"MediatR {typeof(TRequest).Name}";

    /// <summary>Short class name, e.g. <c>"GetProductByIdQuery"</c>.</summary>
    private static readonly string RequestName = typeof(TRequest).Name;

    /// <summary>
    /// Expected handler type name (by convention), e.g.
    /// <c>"GetProductByIdQueryHandler"</c>.
    /// </summary>
    private static readonly string HandlerName = $"{typeof(TRequest).Name}Handler";

    /// <summary><c>"Command"</c>, <c>"Query"</c>, or <c>"Request"</c>.</summary>
    private static readonly string RequestCategory = ResolveCategory(typeof(TRequest));

    // ── IPipelineBehavior implementation ──────────────────────────────────────

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // StartActivity returns null when no listener is registered for this
        // ActivitySource (i.e. tracing is not configured / the sampler drops the
        // span). Guard here so the entire tracing path is a no-op when not in use.
        using var activity = Telemetry.ActivitySource.StartActivity(
            SpanName,
            ActivityKind.Internal);

        if (activity is null)
            return await next(cancellationToken);

        // ── Request tags ──────────────────────────────────────────────────────
        activity.SetTag("mediator.request_name",    RequestName);
        activity.SetTag("mediator.request_category", RequestCategory);
        activity.SetTag("mediator.handler_name",    HandlerName);

        try
        {
            var response = await next(cancellationToken);

            // ── Result inspection (no reflection) ─────────────────────────────
            // Commands and queries return Result / Result<T>. Both inherit from
            // Result, so this single pattern match covers both cases.
            //
            // Domain failures (NotFoundException, ValidationException, etc.) are
            // EXPECTED outcomes — they are tagged for observability but do NOT set
            // the span status to Error, which is reserved for unexpected
            // infrastructure or runtime failures (500-equivalent).
            if (response is Result result)
            {
                activity.SetTag("mediator.result_success", result.IsSuccess);

                if (!result.IsSuccess)
                    activity.SetTag("mediator.error_code", result.Error.Code);
            }

            activity.SetStatus(ActivityStatusCode.Ok);
            return response;
        }
        catch (Exception ex)
        {
            // ── Exception recording ───────────────────────────────────────────
            // Set span status to Error for unexpected exceptions.
            activity.SetStatus(ActivityStatusCode.Error, ex.Message);

            // Record as a span event using OpenTelemetry Semantic Conventions for
            // exceptions. Uses BCL ActivityEvent — no OpenTelemetry.Api package
            // needed in the Application layer.
            //
            // The resulting event is identical to what SDK's RecordException() emits,
            // so backends (Jaeger, Grafana Tempo, Honeycomb) display it correctly.
            activity.AddEvent(new ActivityEvent(
                name: "exception",
                tags: new ActivityTagsCollection
                {
                    { "exception.escaped",    true                        },
                    { "exception.type",       ex.GetType().FullName       },
                    { "exception.message",    ex.Message                  },
                    { "exception.stacktrace", ex.StackTrace ?? string.Empty },
                }));

            throw;
        }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Determines whether <paramref name="type"/> is a <see cref="ICommand"/>,
    /// <c>ICommand&lt;T&gt;</c>, or <c>IQuery&lt;T&gt;</c> and returns the
    /// corresponding category string. Falls back to <c>"Request"</c> for any
    /// plain <see cref="MediatR.IRequest{TResponse}"/> type.
    ///
    /// <para>
    /// Called at static-field initialisation time — once per generic
    /// specialisation, never on the request hot path.
    /// </para>
    /// </summary>
    private static string ResolveCategory(Type type)
    {
        // ICommand (non-generic) — fastest check via IsAssignableFrom
        if (typeof(ICommand).IsAssignableFrom(type))
            return "Command";

        // ICommand<T> and IQuery<T> — requires scanning implemented interfaces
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
