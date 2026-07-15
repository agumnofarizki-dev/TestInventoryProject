using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace InventoryManagement.API.Extensions;

/// <summary>
/// Configures Serilog as the <see cref="Microsoft.Extensions.Logging.ILogger"/>
/// provider for the entire application.
///
/// <para>
/// Call order matters: <c>builder.AddSerilogLogging()</c> must be the first
/// service registration in <c>Program.cs</c> so that startup-time log events
/// (host building, DI validation) are routed through Serilog rather than the
/// default console provider.
/// </para>
///
/// <para>
/// <strong>Architecture</strong>:
/// <list type="bullet">
///   <item>The <em>Application layer</em> depends only on
///   <see cref="Microsoft.Extensions.Logging.ILogger{T}"/> — zero Serilog coupling.</item>
///   <item>Serilog is wired at the <em>host</em> level here and acts as the
///   backing implementation for all <c>ILogger&lt;T&gt;</c> instances.</item>
///   <item>Minimum levels and properties are read from the <c>"Serilog"</c>
///   section in <c>appsettings.json</c>, so operators can tune verbosity
///   without code changes.</item>
///   <item>The rolling-file sink is only activated for non-test environments
///   to prevent test runs from writing files to the project directory.</item>
/// </list>
/// </para>
///
/// <para>
/// <strong>Enrichers applied:</strong>
/// <list type="bullet">
///   <item><c>FromLogContext</c> — picks up properties pushed via
///   <see cref="Serilog.Context.LogContext.PushProperty"/> or
///   <see cref="Microsoft.Extensions.Logging.ILogger.BeginScope"/>
///   (e.g. CorrelationId, RequestId, UserId).</item>
///   <item><c>WithMachineName</c> — adds the OS host name to every event.</item>
///   <item><c>WithEnvironmentName</c> — adds <c>ASPNETCORE_ENVIRONMENT</c>.</item>
///   <item><c>Application</c> property — the service name from
///   <c>Observability:ServiceName</c> in configuration.</item>
/// </list>
/// </para>
/// </summary>
public static class LoggingExtensions
{
    /// <summary>
    /// Registers Serilog as the logging provider and configures Console and
    /// optional File sinks from <c>appsettings.json</c>.
    /// </summary>
    public static WebApplicationBuilder AddSerilogLogging(
        this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, loggerConfig) =>
        {
            var env         = context.HostingEnvironment;
            var config      = context.Configuration;
            var appName     = config["Observability:ServiceName"] ?? "InventoryManagement";

            loggerConfig
                // ── Levels and base sinks from appsettings.json ────────────────
                // Reads: Serilog:MinimumLevel, Serilog:WriteTo (Console),
                //        Serilog:Enrich, Serilog:Properties from configuration.
                .ReadFrom.Configuration(config)
                // ── DI-resolved sinks / enrichers (future use) ────────────────
                .ReadFrom.Services(services)
                // ── Enrichers (code-configured so they are always active) ─────
                .Enrich.FromLogContext()          // CorrelationId, RequestId, UserId from LogContext/BeginScope
                .Enrich.WithMachineName()         // MachineName
                .Enrich.WithEnvironmentName()     // EnvironmentName (ASPNETCORE_ENVIRONMENT)
                .Enrich.WithProperty("Application", appName);  // service identifier

            // ── Rolling file sink ──────────────────────────────────────────────
            // Disabled in test environments to prevent test runs from writing
            // log files to the project directory.
            if (!env.IsEnvironment("Testing"))
            {
                var filePath = config["Serilog:File:Path"]
                               ?? $"logs/{appName.ToLowerInvariant()}-.json";

                var retainCount = config.GetValue("Serilog:File:RetainedFileCountLimit", 14);

                loggerConfig.WriteTo.File(
                    formatter:              new JsonFormatter(),
                    path:                   filePath,
                    rollingInterval:        RollingInterval.Day,
                    retainedFileCountLimit: retainCount,
                    shared:                 false);
            }
        });

        return builder;
    }

    /// <summary>
    /// Adds Serilog's HTTP request logging to the middleware pipeline.
    ///
    /// <para>
    /// Records a single structured log event per request containing:
    /// <c>RequestMethod</c>, <c>RequestPath</c>, <c>StatusCode</c>,
    /// <c>Elapsed</c> (ms), <c>RequestHost</c>, <c>RequestScheme</c>,
    /// and optionally <c>UserId</c> when the request is authenticated.
    /// </para>
    ///
    /// <para>
    /// <strong>Level mapping:</strong>
    /// <list type="table">
    ///   <item><term>Exception</term>    <description><c>Error</c></description></item>
    ///   <item><term>500+</term>         <description><c>Error</c></description></item>
    ///   <item><term>400–499</term>      <description><c>Warning</c></description></item>
    ///   <item><term>/health*</term>     <description><c>Verbose</c> (filtered out in prod)</description></item>
    ///   <item><term>Everything else</term><description><c>Information</c></description></item>
    /// </list>
    /// </para>
    /// </summary>
    public static IApplicationBuilder UseSerilogRequestLoggingWithEnrichment(
        this IApplicationBuilder app)
    {
        return app.UseSerilogRequestLogging(options =>
        {
            // Map log level based on status code / exception
            options.GetLevel = static (ctx, _, ex) =>
                ex is not null || ctx.Response.StatusCode >= 500
                    ? LogEventLevel.Error
                    : ctx.Response.StatusCode >= 400
                        ? LogEventLevel.Warning
                        : ctx.Request.Path.StartsWithSegments("/health")
                            ? LogEventLevel.Verbose
                            : LogEventLevel.Information;

            // Enrich the request log event with additional HTTP context.
            // Runs at response time — user identity is already resolved.
            options.EnrichDiagnosticContext = static (diagnosticContext, httpContext) =>
            {
                diagnosticContext.Set("RequestHost",   httpContext.Request.Host.Value);
                diagnosticContext.Set("RequestScheme", httpContext.Request.Scheme);

                var userId = httpContext.User
                    .FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                if (!string.IsNullOrEmpty(userId))
                    diagnosticContext.Set("UserId", userId);
            };
        });
    }
}
