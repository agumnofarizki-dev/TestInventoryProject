using Asp.Versioning.ApiExplorer;
using InventoryManagement.API.Middlewares;
using InventoryManagement.API.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InventoryManagement.API.Extensions;

/// <summary>
/// Configures the ASP.NET Core middleware pipeline.
///
/// <para>
/// Called once from <c>Program.cs</c>:
/// <code>
///   app.UsePresentation();
/// </code>
/// </para>
///
/// <para>
/// Middleware order is significant in ASP.NET Core — each piece of middleware
/// wraps all subsequent middleware. The order here is:
/// <list type="number">
///   <item>Exception handler — must be outermost so all unhandled exceptions are caught.</item>
///   <item>HTTPS redirection — before routing to normalise the URL.</item>
///   <item>Routing — must precede auth and endpoint middleware.</item>
///   <item>Authorization — after routing (needs route data) and before endpoints.</item>
///   <item>Endpoints — controllers, health checks.</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Health endpoints:</strong>
/// <list type="bullet">
///   <item><c>GET /health</c>       — all registered checks; JSON response.</item>
///   <item><c>GET /health/live</c>  — liveness probe; only the self check (no I/O).</item>
///   <item><c>GET /health/ready</c> — readiness probe; PostgreSQL + Redis checks.</item>
/// </list>
/// </para>
/// </summary>
public static class ApplicationBuilderExtensions
{
    public static WebApplication UsePresentation(this WebApplication app)
    {
        // ── Security headers ──────────────────────────────────────────────────
        // Placed first so that X-Content-Type-Options, X-Frame-Options, etc.
        // are present on ALL responses including error responses.
        app.UseSecurityHeaders();

        // ── Correlation ID ────────────────────────────────────────────────────
        // Must be first: pushes CorrelationId + RequestId into Serilog's
        // LogContext so every log event emitted during this request carries
        // the correlation context. Also echoes X-Correlation-ID in the response.
        app.UseCorrelationId();

        // ── Structured request logging ─────────────────────────────────────────
        // Placed after correlation (so the request log carries CorrelationId)
        // and before the exception handler (so it records the final HTTP status
        // code after exceptions have been mapped to ProblemDetails responses).
        app.UseSerilogRequestLoggingWithEnrichment();

        // ── Developer tools ───────────────────────────────────────────────────
        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI(options =>
            {
                // One tab per API version — new versions appear automatically.
                var provider = app.Services.GetRequiredService<IApiVersionDescriptionProvider>();
                foreach (var description in provider.ApiVersionDescriptions)
                {
                    options.SwaggerEndpoint(
                        url:  $"/swagger/{description.GroupName}/swagger.json",
                        name: $"Inventory Management API {description.GroupName.ToUpperInvariant()}");
                }

                // Serve Swagger UI at the root (http://localhost:{port}/)
                // so developers don't need to remember the /swagger path.
                options.RoutePrefix = string.Empty;

                // Keep the bearer token across page refreshes during development.
                options.ConfigObject.PersistAuthorization = true;
            });
        }

        // ── Global exception handling ─────────────────────────────────────────
        // Catches all unhandled exceptions and emits RFC 7807 ProblemDetails.
        // ExceptionHandlingMiddleware (to be added in Middlewares/) will replace
        // this when it maps domain-specific exceptions to structured errors.
        app.UseExceptionHandler();

        // ── Transport security ────────────────────────────────────────────────
        // HSTS instructs browsers to only connect over HTTPS for the configured
        // max-age period. Only enabled in Production:
        //   - Development uses a self-signed dev certificate; HSTS would pin
        //     that certificate and cause issues after the cert is regenerated.
        //   - The HSTS options (max-age, includeSubDomains) are configured in
        //     ServiceCollectionExtensions.AddPresentation via services.AddHsts().
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();

        // ── CORS ───────────────────────────────────────────────────────────────
        // Must be placed after routing (implicit via MapControllers) but before
        // any authentication/authorization so that preflight OPTIONS requests
        // receive CORS headers without triggering auth challenges.
        // Allowed origins are read from Cors:AllowedOrigins in configuration.
        app.UseCors(CorsExtensions.PolicyName);

        // ── Rate limiting ─────────────────────────────────────────────────────
        // Must be placed after UseExceptionHandler (so 429 responses are also
        // caught and transformed) and after WebApplication's implicit routing
        // (so endpoint metadata — i.e. [EnableRateLimiting] attributes — is
        // available for policy resolution before the limiter runs).
        app.UseRateLimiter();

        // ── Authentication / Authorization ────────────────────────────────────
        // UseAuthentication must come before UseAuthorization — it establishes
        // the ClaimsPrincipal from the incoming JWT so that policy evaluations
        // have an identity to work with.
        app.UseAuthentication();
        app.UseAuthorization();

        // ── Endpoints ─────────────────────────────────────────────────────────
        app.MapControllers();

        // ── Health checks ──────────────────────────────────────────────────────
        // Shared status-code mapping: Degraded is intentionally treated as Healthy
        // (200) because a degraded service can still handle requests; only
        // Unhealthy causes 503 Service Unavailable, which triggers orchestrator
        // restart / load-balancer exclusion.
        var readyStatusCodes = new Dictionary<HealthStatus, int>
        {
            [HealthStatus.Healthy]   = StatusCodes.Status200OK,
            [HealthStatus.Degraded]  = StatusCodes.Status200OK,
            [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
        };

        // Overall: all registered checks — used for monitoring dashboards.
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter  = HealthCheckResponseWriter.WriteResponse,
            ResultStatusCodes =
            {
                [HealthStatus.Healthy]   = StatusCodes.Status200OK,
                [HealthStatus.Degraded]  = StatusCodes.Status200OK,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
            },
        }).RequireRateLimiting(RateLimitPolicies.Internal).AllowAnonymous();

        // Liveness: only the "self" check — confirms the process is responding.
        // No database or cache I/O. A Kubernetes liveness probe calls this;
        // failure triggers a pod restart.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate      = check => check.Tags.Contains("live"),
            ResponseWriter = HealthCheckResponseWriter.WriteResponse,
            ResultStatusCodes =
            {
                [HealthStatus.Healthy]   = StatusCodes.Status200OK,
                [HealthStatus.Degraded]  = StatusCodes.Status200OK,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
            },
        }).RequireRateLimiting(RateLimitPolicies.Internal).AllowAnonymous();

        // Readiness: only checks tagged "ready" (PostgreSQL, Redis).
        // A Kubernetes readiness probe calls this; failure removes the pod
        // from the Service endpoints so no new traffic is routed to it.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate      = check => check.Tags.Contains("ready"),
            ResponseWriter = HealthCheckResponseWriter.WriteResponse,
            ResultStatusCodes =
            {
                [HealthStatus.Healthy]   = StatusCodes.Status200OK,
                [HealthStatus.Degraded]  = StatusCodes.Status200OK,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
            },
        }).RequireRateLimiting(RateLimitPolicies.Internal).AllowAnonymous();

        return app;
    }
}
