using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour dedicated to performance monitoring.
/// Measures the execution time of every request and logs a warning when it
/// exceeds the configurable threshold defined in
/// <see cref="PerformanceBehaviorOptions.WarningThresholdMs"/>.
///
/// <para>
/// Pipeline position:
///   UnhandledExceptionBehavior → LoggingBehavior → <strong>PerformanceBehavior</strong>
///   → AuthorizationBehavior → ValidationBehavior → Handler
/// </para>
///
/// <para>
/// Sitting inside <see cref="LoggingBehavior{TRequest,TResponse}"/> means the
/// elapsed time measured here covers only the authorization gate, the validation
/// gate, and the handler — not the logging envelope itself. This gives the true
/// cost of servicing a request.
/// </para>
///
/// <para>
/// <strong>Configuration</strong>: the warning threshold is read from
/// <see cref="PerformanceBehaviorOptions"/> at runtime, so it can be changed
/// without redeployment by updating <c>appsettings.json</c> and reloading
/// configuration. See <see cref="PerformanceBehaviorOptions"/> for the binding
/// path and default value.
/// </para>
/// </summary>
public sealed class PerformanceBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<PerformanceBehavior<TRequest, TResponse>> _logger;
    private readonly PerformanceBehaviorOptions _options;

    public PerformanceBehavior(
        ILogger<PerformanceBehavior<TRequest, TResponse>> logger,
        IOptions<PerformanceBehaviorOptions> options)
    {
        _logger = logger;
        _options = options.Value;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();

        var response = await next(cancellationToken);

        var elapsedMs = (long)System.Diagnostics.Stopwatch
            .GetElapsedTime(start)
            .TotalMilliseconds;

        if (elapsedMs > _options.WarningThresholdMs)
        {
            _logger.LogWarning(
                "Slow request: {RequestName} completed in {ElapsedMs}ms " +
                "(threshold: {ThresholdMs}ms). " +
                "Consider optimising the query or adding caching.",
                typeof(TRequest).Name,
                elapsedMs,
                _options.WarningThresholdMs);
        }

        return response;
    }
}
