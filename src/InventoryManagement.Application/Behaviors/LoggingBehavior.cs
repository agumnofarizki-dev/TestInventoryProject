using InventoryManagement.Application.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace InventoryManagement.Application.Behaviors;

/// <summary>
/// MediatR pipeline behaviour that records the full lifecycle of every
/// request: entry, execution time, and any exception raised.
///
/// <para>
/// Pipeline position:
///   UnhandledExceptionBehavior → <strong>LoggingBehavior</strong> → PerformanceBehavior
///   → AuthorizationBehavior → ValidationBehavior → Handler
/// </para>
///
/// <para>
/// Three things are measured and logged:
/// <list type="number">
///   <item>
///     <term>Request name</term>
///     <description>Logged at <c>Information</c> on entry so every request
///     leaves a trace even if it later fails.</description>
///   </item>
///   <item>
///     <term>Execution time</term>
///     <description>Elapsed milliseconds from entry to exit, logged on both
///     successful completion and on exception. Uses
///     <see cref="System.Diagnostics.Stopwatch.GetTimestamp"/> for
///     high-resolution, allocation-free timing.</description>
///   </item>
///   <item>
///     <term>Exceptions</term>
///     <description>Any exception that escapes the inner pipeline is caught,
///     logged at <c>Warning</c> level with the elapsed time and exception
///     type, then rethrown unchanged.
///     <see cref="UnhandledExceptionBehavior{TRequest,TResponse}"/> (the outer
///     wrapper) subsequently logs unexpected exceptions at <c>Error</c> level
///     with the full stack trace — the two logs are complementary.</description>
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Note on Serilog</strong>: this behavior uses only
/// <see cref="ILogger{TCategoryName}"/> from
/// <c>Microsoft.Extensions.Logging.Abstractions</c>. Serilog (or any other
/// structured-logging provider) is configured at the host level and is not
/// referenced here.
/// </para>
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;
    private readonly ICurrentUser _currentUser;

    public LoggingBehavior(
        ILogger<LoggingBehavior<TRequest, TResponse>> logger,
        ICurrentUser currentUser)
    {
        _logger      = logger;
        _currentUser = currentUser;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;

        // Push request + user context into the logging scope so that every
        // log event emitted during this handler carries these properties.
        // Uses ILogger.BeginScope (Microsoft.Extensions.Logging) — zero Serilog
        // coupling. The Serilog.Extensions.Logging bridge automatically picks
        // up scope dictionaries and adds them as structured log properties.
        using var scope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["RequestName"] = requestName,
            ["RequestType"] = typeof(TRequest).FullName,
            ["UserId"]      = _currentUser.UserId?.ToString(),
            ["UserName"]    = _currentUser.UserName,
        });

        // ── Entry ──────────────────────────────────────────────────────────
        _logger.LogInformation(
            "Handling {RequestName}",
            requestName);

        var timestamp = System.Diagnostics.Stopwatch.GetTimestamp();

        try
        {
            var response = await next(cancellationToken);

            // ── Success ────────────────────────────────────────────────────
            var elapsedMs = GetElapsedMs(timestamp);

            _logger.LogInformation(
                "Handled {RequestName} in {ElapsedMs}ms",
                requestName,
                elapsedMs);

            return response;
        }
        catch (Exception ex)
        {
            // ── Exception ──────────────────────────────────────────────────
            // Log at Warning (not Error) because most exceptions that reach
            // this point are expected domain failures (UnauthorizedException,
            // etc.). UnhandledExceptionBehavior — the outer wrapper — promotes
            // truly unexpected exceptions to Error with the full stack trace.
            var elapsedMs = GetElapsedMs(timestamp);

            _logger.LogWarning(
                ex,
                "Request {RequestName} threw {ExceptionType} after {ElapsedMs}ms: {Message}",
                requestName,
                ex.GetType().Name,
                elapsedMs,
                ex.Message);

            throw;
        }
    }

    private static long GetElapsedMs(long startTimestamp) =>
        (long)System.Diagnostics.Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
}
