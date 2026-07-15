namespace InventoryManagement.API.Middlewares;

/// <summary>
/// Adds defensive HTTP security response headers to every response.
///
/// <para>
/// Headers are injected via <c>Response.OnStarting</c> so they are guaranteed
/// to be written even when a prior middleware short-circuits the pipeline
/// (e.g. rate limiting returns 429 without calling the next delegate). The
/// callback fires exactly once, just before the first byte of the response
/// body is flushed.
/// </para>
///
/// <para>
/// <strong>Header rationale (API-specific):</strong>
/// <list type="bullet">
///   <item>
///     <strong>X-Content-Type-Options: nosniff</strong> — Prevents browsers and
///     HTTP clients from MIME-sniffing the response body.  Critical even for
///     APIs: an attacker who can influence a JSON response body could cause
///     a browser to interpret it as HTML or script without this header.
///   </item>
///   <item>
///     <strong>X-Frame-Options: DENY</strong> — Prevents the API responses
///     from being framed.  Protects Swagger UI from clickjacking attacks
///     when the developer UI is served in browser contexts.
///   </item>
///   <item>
///     <strong>Referrer-Policy: strict-origin-when-cross-origin</strong> —
///     Limits the <c>Referer</c> header sent by clients to only the origin
///     (no path/query) on cross-origin requests.  Prevents leaking API
///     URL paths (which can contain identifiers or filters) to third-party
///     analytics on client pages.
///   </item>
///   <item>
///     <strong>X-Permitted-Cross-Domain-Policies: none</strong> — Disallows
///     Flash/Silverlight cross-domain policy files.  Harmless for modern APIs
///     and closes a legacy attack vector.
///   </item>
///   <item>
///     <strong>Permissions-Policy</strong> — Explicitly disables powerful
///     browser features.  Harmless for a JSON API; provides defence in depth
///     if a Swagger UI page is ever compromised.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Headers deliberately omitted:</strong>
/// <list type="bullet">
///   <item>
///     <c>Strict-Transport-Security</c> — Set by <c>app.UseHsts()</c> which
///     correctly skips HSTS on HTTP connections and in Development.
///   </item>
///   <item>
///     <c>Content-Security-Policy</c> — Primarily a HTML-page concern; a
///     restrictive API-level CSP adds marginal value and risks breaking
///     legitimate clients.  Add per-endpoint or via the Swagger UI host if
///     needed.
///   </item>
///   <item>
///     <c>X-XSS-Protection</c> — Deprecated in modern browsers.  Enabling
///     it can introduce new vulnerabilities in older browsers; omitted
///     intentionally.
///   </item>
///   <item>
///     <c>Cache-Control</c> — Set per-endpoint; a blanket <c>no-store</c>
///     would break legitimate caching of public catalogue endpoints.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// The <c>Server</c> header is suppressed at the Kestrel level in
/// <c>Program.cs</c> (<c>options.AddServerHeader = false</c>), not here,
/// because header removal must happen before the response pipeline runs.
/// </para>
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        // Register headers via OnStarting so they apply to all responses
        // (200s, 4xxs, 5xxs, short-circuits from rate limiting, etc.)
        // even when inner middleware has already started processing.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"]          = "nosniff";
            headers["X-Frame-Options"]                 = "DENY";
            headers["Referrer-Policy"]                 = "strict-origin-when-cross-origin";
            headers["X-Permitted-Cross-Domain-Policies"] = "none";
            headers["Permissions-Policy"]              =
                "geolocation=(), camera=(), microphone=(), payment=(), usb=()";

            return Task.CompletedTask;
        });

        return _next(context);
    }
}

/// <summary>
/// Extension method that wires <see cref="SecurityHeadersMiddleware"/> into
/// the ASP.NET Core middleware pipeline.
/// </summary>
public static class SecurityHeadersMiddlewareExtensions
{
    /// <summary>
    /// Adds the <see cref="SecurityHeadersMiddleware"/> to the pipeline.
    /// Place this call before <c>UseExceptionHandler</c> so that security
    /// headers are present even on error responses.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        => app.UseMiddleware<SecurityHeadersMiddleware>();
}
