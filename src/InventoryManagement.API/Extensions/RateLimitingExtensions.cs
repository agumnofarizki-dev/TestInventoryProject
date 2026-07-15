using System.Globalization;
using System.Threading.RateLimiting;
using InventoryManagement.API.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace InventoryManagement.API.Extensions;

/// <summary>
/// Configures ASP.NET Core's built-in rate limiting with six named, per-client
/// (IP-partitioned) policies.
///
/// <para>
/// <strong>Algorithm choices:</strong>
/// <list type="table">
///   <listheader>
///     <term>Policy</term>
///     <description>Algorithm — Rationale</description>
///   </listheader>
///   <item>
///     <term>default</term>
///     <description>Fixed Window — safe catch-all; predictable behaviour.</description>
///   </item>
///   <item>
///     <term>read-only</term>
///     <description>Sliding Window — avoids the burst-at-window-boundary problem
///     common in Fixed Window for high-frequency polling clients.</description>
///   </item>
///   <item>
///     <term>write</term>
///     <description>Fixed Window — strict, simple limit for mutations that can
///     trigger cache invalidation and audit writes.</description>
///   </item>
///   <item>
///     <term>search</term>
///     <description>Sliding Window — search queries are CPU-intensive; a smooth
///     window distributes load more evenly than a hard fixed reset.</description>
///   </item>
///   <item>
///     <term>authentication</term>
///     <description>Fixed Window — hard reset at each interval deters
///     brute-force and credential-stuffing attacks; no queuing means
///     attacker requests receive an immediate 429.</description>
///   </item>
///   <item>
///     <term>internal</term>
///     <description>Fixed Window — generous limit for Kubernetes probes and
///     monitoring dashboards; no queuing to avoid probe timeouts.</description>
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Client identification:</strong> Requests are partitioned by the
/// originating IP address.  Behind a trusted reverse proxy, the
/// <c>X-Forwarded-For</c> header is used.  See
/// <see cref="GetClientKey"/> for the resolution order and security notes.
/// </para>
///
/// <para>
/// <strong>Test environments:</strong> When <c>RateLimiting:Enabled</c> is
/// <c>false</c> every policy is replaced with a no-op limiter so integration
/// tests are not rejected by their own requests.
/// </para>
/// </summary>
public static class RateLimitingExtensions
{
    /// <summary>
    /// Registers all named rate-limit policies and configures the 429 response.
    /// Called from <see cref="ServiceCollectionExtensions.AddPresentation"/>.
    /// </summary>
    public static IServiceCollection AddRateLimitingExtension(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(RateLimitSettings.SectionName)
            .Get<RateLimitSettings>() ?? new RateLimitSettings();

        services.AddRateLimiter(options =>
        {
            // Default rejection status code — overridden in OnRejected below
            // with a full RFC 7807 ProblemDetails body.
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            if (!settings.Enabled)
            {
                // Swap every named policy for a no-op limiter so that
                // [EnableRateLimiting] attributes on controllers still resolve
                // without error, but no request is ever actually limited.
                foreach (var policyName in RateLimitPolicies.All)
                {
                    var captured = policyName;
                    options.AddPolicy<string>(captured,
                        _ => RateLimitPartition.GetNoLimiter(captured));
                }

                return;
            }

            // ── 429 rejection handler ──────────────────────────────────────────
            options.OnRejected = async (ctx, ct) =>
            {
                // Set Retry-After header BEFORE the response body is written
                // because headers cannot be appended after body transmission begins.
                if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    ctx.HttpContext.Response.Headers.RetryAfter =
                        ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                }

                // Log the rejection — policy name is not directly available in
                // the callback, but method + path + client gives enough context
                // to diagnose abuse patterns without logging sensitive data.
                var logger = ctx.HttpContext.RequestServices
                    .GetService<ILoggerFactory>()
                    ?.CreateLogger("InventoryManagement.API.RateLimiting");

                logger?.LogWarning(
                    "Rate limit exceeded: {Method} {Path} from client {ClientKey}",
                    ctx.HttpContext.Request.Method,
                    ctx.HttpContext.Request.Path.Value,
                    GetClientKey(ctx.HttpContext));

                // Write RFC 7807 ProblemDetails — consistent with the rest of
                // the API's error shape (see ExceptionHandlingMiddleware).
                // IProblemDetailsService applies CustomizeProblemDetails which
                // already adds "traceId" to every response.
                var problemDetailsService = ctx.HttpContext.RequestServices
                    .GetService<IProblemDetailsService>();

                if (problemDetailsService is not null)
                {
                    await problemDetailsService.WriteAsync(new ProblemDetailsContext
                    {
                        HttpContext    = ctx.HttpContext,
                        ProblemDetails =
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Title  = "Too Many Requests",
                            Type   = "https://httpstatuses.io/429",
                            Detail = "Rate limit exceeded. Please retry after the indicated period.",
                        },
                    });
                }
                else
                {
                    // Fallback: plain JSON 429 when ProblemDetails service is unavailable.
                    ctx.HttpContext.Response.ContentType = "application/problem+json";
                    await ctx.HttpContext.Response.WriteAsJsonAsync(new
                    {
                        status  = 429,
                        title   = "Too Many Requests",
                        type    = "https://httpstatuses.io/429",
                        detail  = "Rate limit exceeded. Please retry after the indicated period.",
                        traceId = ctx.HttpContext.TraceIdentifier,
                    }, ct);
                }
            };

            // ── default ────────────────────────────────────────────────────────
            // Fixed Window — catch-all for any endpoint without a specific policy.
            options.AddPolicy<string>(RateLimitPolicies.Default, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientKey(context),
                    factory:      _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit          = settings.Default.PermitLimit,
                        Window               = TimeSpan.FromSeconds(settings.Default.WindowSeconds),
                        QueueLimit           = settings.Default.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));

            // ── read-only ──────────────────────────────────────────────────────
            // Sliding Window — smoothed limit for GET endpoints; avoids the
            // double-burst problem that Fixed Window exhibits at window boundaries.
            options.AddPolicy<string>(RateLimitPolicies.ReadOnly, context =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: GetClientKey(context),
                    factory:      _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit          = settings.ReadOnly.PermitLimit,
                        Window               = TimeSpan.FromSeconds(settings.ReadOnly.WindowSeconds),
                        SegmentsPerWindow    = settings.ReadOnly.SegmentsPerWindow,
                        QueueLimit           = settings.ReadOnly.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));

            // ── write ──────────────────────────────────────────────────────────
            // Fixed Window — strict, predictable limit for state-mutating operations.
            options.AddPolicy<string>(RateLimitPolicies.Write, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientKey(context),
                    factory:      _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit          = settings.Write.PermitLimit,
                        Window               = TimeSpan.FromSeconds(settings.Write.WindowSeconds),
                        QueueLimit           = settings.Write.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));

            // ── search ─────────────────────────────────────────────────────────
            // Sliding Window — CPU-intensive search queries; shorter window (30 s)
            // with smooth distribution prevents database saturation under load.
            options.AddPolicy<string>(RateLimitPolicies.Search, context =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: GetClientKey(context),
                    factory:      _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit          = settings.Search.PermitLimit,
                        Window               = TimeSpan.FromSeconds(settings.Search.WindowSeconds),
                        SegmentsPerWindow    = settings.Search.SegmentsPerWindow,
                        QueueLimit           = settings.Search.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));

            // ── authentication ─────────────────────────────────────────────────
            // Fixed Window — hard reset deters credential-stuffing attacks.
            // QueueLimit = 0: excess attempts are rejected immediately (no queuing)
            // so attackers cannot gain extra attempts by flooding the queue.
            options.AddPolicy<string>(RateLimitPolicies.Authentication, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientKey(context),
                    factory:      _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit          = settings.Authentication.PermitLimit,
                        Window               = TimeSpan.FromSeconds(settings.Authentication.WindowSeconds),
                        QueueLimit           = settings.Authentication.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));

            // ── internal ───────────────────────────────────────────────────────
            // Fixed Window — generous limit for health-check endpoints and
            // monitoring dashboards.  QueueLimit = 0 prevents Kubernetes
            // liveness probes from timing out while waiting in queue.
            options.AddPolicy<string>(RateLimitPolicies.Internal, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientKey(context),
                    factory:      _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit          = settings.Internal.PermitLimit,
                        Window               = TimeSpan.FromSeconds(settings.Internal.WindowSeconds),
                        QueueLimit           = settings.Internal.QueueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    }));
        });

        return services;
    }

    // ── Client key resolution ──────────────────────────────────────────────────

    /// <summary>
    /// Extracts a stable client identifier to use as the rate-limit partition key.
    ///
    /// <para>
    /// Resolution order:
    /// <list type="number">
    ///   <item>
    ///     <c>X-Forwarded-For</c> header — first IP in the comma-separated list.
    ///     Used when the API is behind a trusted reverse proxy (nginx, YARP,
    ///     Kubernetes Ingress) that sets this header.
    ///   </item>
    ///   <item>
    ///     <c>HttpConnection.RemoteIpAddress</c> — the TCP-level source IP.
    ///     Used when no proxy header is present (direct connections, local dev).
    ///   </item>
    ///   <item>
    ///     <c>"unknown"</c> — fallback when neither source is available (e.g. unit
    ///     tests with mock connections).  All "unknown" requests share a single
    ///     partition, so this is intentionally conservative.
    ///   </item>
    /// </list>
    /// </para>
    ///
    /// <para>
    /// <strong>Security note:</strong> <c>X-Forwarded-For</c> can be spoofed on
    /// the public internet if the reverse proxy does not strip and rewrite it.
    /// Validate that your ingress controller is configured to overwrite this header
    /// with the verified client IP before relying on it for rate limiting.
    /// </para>
    /// </summary>
    private static string GetClientKey(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwarded)
            && forwarded.Count > 0
            && !string.IsNullOrWhiteSpace(forwarded[0]))
        {
            // Take the leftmost entry — the original client IP in standard
            // X-Forwarded-For: client, proxy1, proxy2 format.
            return forwarded[0]!.Split(',')[0].Trim();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
