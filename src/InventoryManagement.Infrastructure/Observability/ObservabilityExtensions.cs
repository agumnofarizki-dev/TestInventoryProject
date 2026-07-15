using InventoryManagement.Application.Common.Observability;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace InventoryManagement.Infrastructure.Observability;

/// <summary>
/// Extension methods that register the OpenTelemetry observability pipeline with
/// the .NET DI container.
///
/// <para>
/// Call <c>services.AddObservability(configuration)</c> once from
/// <c>Infrastructure/DependencyInjection.cs</c>.  The three internal methods
/// (<see cref="AddTracing"/>, <see cref="AddMetrics"/>,
/// <see cref="AddObservabilityLogging"/>) are kept separate so each concern can
/// evolve independently.
/// </para>
/// </summary>
public static class ObservabilityExtensions
{
    /// <summary>
    /// Registers the OpenTelemetry SDK, configures OTel resource attributes, and
    /// wires up tracing, metrics, and logging sub-pipelines.
    /// </summary>
    /// <param name="services">The DI service collection.</param>
    /// <param name="configuration">
    /// Application configuration — reads the <c>"Observability"</c> section.
    /// </param>
    public static IServiceCollection AddObservability(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<ObservabilitySettings>()
            .Bind(configuration.GetSection(ObservabilitySettings.SectionName))
            .ValidateOnStart();

        var settings = configuration
            .GetSection(ObservabilitySettings.SectionName)
            .Get<ObservabilitySettings>() ?? new ObservabilitySettings();

        services
            .AddOpenTelemetry()
            // Configure the OTel resource once — it is automatically propagated to
            // the tracing, metrics, and logging providers.
            .ConfigureResource(resource => resource
                .AddService(
                    serviceName: settings.ServiceName,
                    serviceVersion: settings.ServiceVersion)
                .AddAttributes(new Dictionary<string, object>
                {
                    ["deployment.environment"] = settings.Environment
                }))
            .WithTracing(builder => builder.AddTracing(settings))
            .WithMetrics(builder => builder.AddMetrics(settings))
            .WithLogging(builder => builder.AddObservabilityLogging(settings));

        return services;
    }

    // ── Tracing ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Configures the tracer provider.
    ///
    /// <list type="bullet">
    ///   <item>Subscribes to <see cref="Telemetry.ActivitySource"/> for custom spans.</item>
    ///   <item>Adds ASP.NET Core auto-instrumentation (incoming HTTP requests).</item>
    ///   <item>Captures exceptions as span events (<c>exception.type</c>, <c>exception.message</c>, <c>exception.stacktrace</c>).</item>
    ///   <item>Enriches spans with <c>user_agent.original</c> and <c>client.address</c>.</item>
    ///   <item>Adds EF Core instrumentation — SQL command spans with <c>db.statement</c>, <c>db.system</c>, <c>db.name</c>.</item>
    ///   <item>Optionally attaches the console exporter (dev/debug only).</item>
    /// </list>
    ///
    /// <para>
    /// <b>Auto-captured attributes (OpenTelemetry Semantic Conventions for HTTP):</b>
    /// <c>http.request.method</c>, <c>http.route</c>, <c>http.response.status_code</c>,
    /// <c>url.scheme</c>, <c>server.address</c>, <c>network.protocol.version</c>.
    /// Span duration is the request processing time end-to-end.
    /// </para>
    ///
    /// <para>
    /// <b>Not yet instrumented</b>: Redis, HttpClient.
    /// </para>
    /// </summary>
    private static TracerProviderBuilder AddTracing(
        this TracerProviderBuilder builder,
        ObservabilitySettings settings)
    {
        builder
            .AddSource(Telemetry.ServiceName)
            .AddAspNetCoreInstrumentation(options =>
            {
                // Exclude noisy health-check and metrics scrape endpoints from traces.
                options.Filter = ctx =>
                    !ctx.Request.Path.StartsWithSegments("/health") &&
                    !ctx.Request.Path.StartsWithSegments("/metrics");

                // Record exceptions as span events with exception.type, exception.message,
                // and exception.stacktrace attributes. Hooks into both the
                // Microsoft.AspNetCore.Diagnostics.UnhandledException and
                // HandledException DiagnosticSource events, so exceptions caught by
                // ExceptionHandlingMiddleware (IExceptionHandler) are also captured.
                options.RecordException = true;

                // Enrich spans with request-level context beyond the OTel defaults.
                // `static` lambda prevents unintentional captures (zero allocation).
                options.EnrichWithHttpRequest = static (activity, request) =>
                {
                    if (request.Headers.TryGetValue("User-Agent", out var ua) && ua.Count > 0)
                        activity.SetTag("user_agent.original", ua[0]);

                    // Client IP: honour X-Forwarded-For set by a reverse proxy; fall back to
                    // the direct TCP connection address.
                    if (request.Headers.TryGetValue("X-Forwarded-For", out var forwarded) &&
                        forwarded.Count > 0)
                        activity.SetTag("client.address", forwarded[0]);
                    else if (request.HttpContext.Connection.RemoteIpAddress is { } remote)
                        activity.SetTag("client.address", remote.ToString());
                };

                // Promote exception type to a span tag so backends (Jaeger, Grafana Tempo,
                // Honeycomb) can filter and alert on it without scanning span events.
                options.EnrichWithException = static (activity, exception) =>
                    activity.SetTag("exception.type", exception.GetType().FullName);
            });

        // ── Future: additional sources ─────────────────────────────────────
        // .AddSource("MassTransit")
        // .AddRedisInstrumentation()
        // .AddHttpClientInstrumentation()

        // EF Core: creates a child span for every SQL command executed via the
        // DbContext. SQL statement text is captured as db.statement by default.
        // Parameter values are NOT captured by default (SetDbQueryParameters = false)
        // which is the safe production default — bound values stay as @p0 placeholders.
        // SlowQueryInterceptor (Persistence layer) adds db.slow_query = true
        // when the command exceeds the configured threshold.
        builder.AddEntityFrameworkCoreInstrumentation();

        // OTLP: route spans to any W3C-compliant collector (OpenTelemetry Collector,
        // Jaeger ≥ 1.35, Grafana Alloy, Honeycomb, Datadog, etc.).
        // Disabled when OtlpEndpoint is absent — no-op in Development by default.
        if (!string.IsNullOrEmpty(settings.OtlpEndpoint))
            builder.AddOtlpExporter(o => ConfigureOtlp(o, settings));

        // ── Future: Sampling ───────────────────────────────────────────────
        // .SetSampler(new TraceIdRatioBasedSampler(settings.SamplingRatio))

        if (settings.EnableConsoleExporter)
            builder.AddConsoleExporter();

        return builder;
    }

    // ── Metrics ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Configures the meter provider.
    ///
    /// <list type="bullet">
    ///   <item>Subscribes to <see cref="Telemetry.Meter"/> for custom measurements.</item>
    ///   <item>Adds .NET runtime instrumentation (GC, ThreadPool, JIT metrics).</item>
    ///   <item>Adds built-in ASP.NET Core metrics.</item>
    ///   <item>Optionally attaches the console exporter (dev/debug only).</item>
    /// </list>
    ///
    /// <para>
    /// <b>Not yet instrumented</b>: EF Core, Redis, HttpClient.
    /// </para>
    /// </summary>
    private static MeterProviderBuilder AddMetrics(
        this MeterProviderBuilder builder,
        ObservabilitySettings settings)
    {
        builder
            .AddMeter(Telemetry.ServiceName)
            .AddRuntimeInstrumentation()
            .AddAspNetCoreInstrumentation();

        // ── Future: additional meters ──────────────────────────────────────
        // .AddMeter("MassTransit")

        // OTLP: route metric points to the same collector as traces.
        if (!string.IsNullOrEmpty(settings.OtlpEndpoint))
            builder.AddOtlpExporter(o => ConfigureOtlp(o, settings));

        // ── Future: Prometheus exporter ────────────────────────────────────
        // .AddPrometheusExporter()

        if (settings.EnableConsoleExporter)
            builder.AddConsoleExporter();

        return builder;
    }

    // ── Logging ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Configures the OpenTelemetry log processor.
    ///
    /// <para>
    /// Integrates <see cref="Microsoft.Extensions.Logging.ILogger"/> with the
    /// OTel pipeline so structured log records are enriched with trace context
    /// (TraceId, SpanId) and can be exported alongside traces.
    /// </para>
    ///
    /// <para>
    /// No exporter is attached here. Structured logs are still written by the
    /// existing Microsoft.Extensions.Logging providers (console, etc.).
    /// </para>
    /// </summary>
    private static LoggerProviderBuilder AddObservabilityLogging(
        this LoggerProviderBuilder builder,
        ObservabilitySettings settings)
    {
        // Resource attributes are inherited from ConfigureResource() at the
        // IOpenTelemetryBuilder level — no additional configuration is needed here
        // until an exporter is attached.

        // OTLP: route log records to the same collector as traces and metrics,
        // enabling correlated queries across all three signals.
        if (!string.IsNullOrEmpty(settings.OtlpEndpoint))
            builder.AddOtlpExporter(o => ConfigureOtlp(o, settings));

        return builder;
    }

    // ── OTLP shared configuration ─────────────────────────────────────────────

    /// <summary>
    /// Applies endpoint, protocol, and optional auth headers to an
    /// <see cref="OtlpExporterOptions"/> instance.
    ///
    /// <para>
    /// Called identically for tracing, metrics, and logging so all three signals
    /// share the same destination. To route signals to different collectors, split
    /// this into per-signal overloads.
    /// </para>
    /// </summary>
    private static void ConfigureOtlp(OtlpExporterOptions options, ObservabilitySettings settings)
    {
        options.Endpoint = new Uri(settings.OtlpEndpoint!);
        options.Protocol = settings.OtlpProtocol;

        if (!string.IsNullOrEmpty(settings.OtlpHeaders))
            options.Headers = settings.OtlpHeaders;
    }
}

