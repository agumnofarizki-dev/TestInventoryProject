using Serilog.Context;

namespace InventoryManagement.API.Middlewares;

/// <summary>
/// Middleware that establishes a per-request Correlation ID and pushes it —
/// along with the ASP.NET Core <c>TraceIdentifier</c> — into Serilog's
/// <see cref="LogContext"/> so every log event emitted during the request
/// automatically carries the correlation context.
///
/// <para>
/// <strong>Correlation ID resolution (in priority order):</strong>
/// <list type="number">
///   <item>
///     If the incoming request contains an <c>X-Correlation-ID</c> header
///     with a non-empty value, that value is reused. This allows upstream
///     callers (API gateways, integration tests, client SDKs) to trace a
///     request across service boundaries.
///   </item>
///   <item>
///     Otherwise, a new <see cref="Guid"/> is generated (32-character hex,
///     no dashes) and used as the correlation ID.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>What is stored / propagated:</strong>
/// <list type="bullet">
///   <item>
///     <c>HttpContext.Items["CorrelationId"]</c> — available to any
///     middleware or filter downstream.
///   </item>
///   <item>
///     <c>X-Correlation-ID</c> response header — allows clients to
///     quote the ID when reporting issues.
///   </item>
///   <item>
///     Serilog <see cref="LogContext"/> properties <c>CorrelationId</c>
///     and <c>RequestId</c> — automatically added to every log event
///     emitted within the scope of this request.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Security note:</strong> The header value is accepted as-is but
/// truncated to 128 characters to prevent oversized headers from polluting
/// log storage.
/// </para>
/// </summary>
public sealed class CorrelationIdMiddleware
{
    internal const  string CorrelationIdHeader  = "X-Correlation-ID";
    internal const  string CorrelationIdItemKey = "CorrelationId";
    private  const  int    MaxHeaderLength       = 128;

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context.Request);

        // Make the ID available to downstream middleware and controllers.
        context.Items[CorrelationIdItemKey] = correlationId;

        // Echo back so clients can correlate their request with server logs.
        context.Response.Headers[CorrelationIdHeader] = correlationId;

        // Push into Serilog's LogContext — automatically enriches every log
        // event emitted during this request with CorrelationId and RequestId.
        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("RequestId",     context.TraceIdentifier))
        {
            await _next(context);
        }
    }

    private static string ResolveCorrelationId(HttpRequest request)
    {
        if (request.Headers.TryGetValue(CorrelationIdHeader, out var values)
            && values.Count > 0
            && !string.IsNullOrWhiteSpace(values[0]))
        {
            // Accept the caller-supplied ID but cap its length.
            var supplied = values[0]!.Trim();
            return supplied.Length <= MaxHeaderLength
                ? supplied
                : supplied[..MaxHeaderLength];
        }

        return Guid.NewGuid().ToString("N");
    }
}

/// <summary>
/// Extension method to register <see cref="CorrelationIdMiddleware"/> in the
/// ASP.NET Core middleware pipeline.
/// </summary>
public static class CorrelationIdMiddlewareExtensions
{
    /// <summary>
    /// Adds <see cref="CorrelationIdMiddleware"/> to the pipeline.
    /// Must be placed before all other middleware so that the correlation
    /// context is available to every subsequent component and log event.
    /// </summary>
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app)
        => app.UseMiddleware<CorrelationIdMiddleware>();
}
