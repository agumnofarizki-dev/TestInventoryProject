using OpenTelemetry.Exporter;

namespace InventoryManagement.Infrastructure.Observability;

/// <summary>
/// Strongly-typed configuration options for the OpenTelemetry observability pipeline.
/// Bound from the <c>"Observability"</c> section in <c>appsettings.json</c>.
/// </summary>
/// <remarks>
/// Future fields (<c>OtlpEndpoint</c>, <c>SamplingRatio</c>) are intentionally
/// commented out — uncomment them once an exporter is configured.
/// </remarks>
public sealed class ObservabilitySettings
{
    /// <summary>Key in <c>appsettings.json</c> (and environment overrides).</summary>
    public const string SectionName = "Observability";

    /// <summary>
    /// OTel resource attribute <c>service.name</c>. Identifies this service in
    /// distributed traces and dashboards.
    /// </summary>
    public string ServiceName { get; init; } = "InventoryManagement";

    /// <summary>
    /// OTel resource attribute <c>service.version</c>. Should match the deployed
    /// application version (e.g. SemVer from CI/CD).
    /// </summary>
    public string ServiceVersion { get; init; } = "1.0.0";

    /// <summary>
    /// OTel resource attribute <c>deployment.environment</c>.
    /// Typical values: <c>Development</c>, <c>Staging</c>, <c>Production</c>.
    /// </summary>
    public string Environment { get; init; } = "Development";

    /// <summary>
    /// When <see langword="true"/>, a human-readable console exporter is attached
    /// to both the tracer and meter providers. Intended for local development only.
    /// Override via environment variable or <c>appsettings.Development.json</c>.
    /// </summary>
    public bool EnableConsoleExporter { get; init; } = false;

    // ── EF Core ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Duration threshold in milliseconds above which a database command span is
    /// tagged with <c>db.slow_query = true</c>. Set to <c>0</c> to disable.
    /// </summary>
    /// <remarks>
    /// Detection is performed by <c>SlowQueryInterceptor</c> registered in the
    /// Persistence layer. The tag is added to the individual command span so you
    /// can filter for slow queries in any OTel-compatible backend.
    /// SQL statement text is always captured as <c>db.statement</c> (parameter
    /// values are NOT included by default — they remain as <c>@p0</c> placeholders).
    /// </remarks>
    public int SlowQueryThresholdMs { get; init; } = 1000;

    // ── OTLP exporter ─────────────────────────────────────────────────────────

    /// <summary>
    /// Base endpoint of the OTLP receiver (collector or backend).
    /// When <see langword="null"/> or empty the OTLP exporter is disabled.
    /// <para>
    /// gRPC default  : <c>http://otel-collector:4317</c><br/>
    /// HTTP/Protobuf : <c>http://otel-collector:4318</c>
    /// </para>
    /// Override via environment variable:
    /// <c>Observability__OtlpEndpoint=http://collector:4317</c>
    /// </summary>
    public string? OtlpEndpoint { get; init; }

    /// <summary>
    /// Wire-format used to send telemetry to the OTLP receiver.
    /// Accepted values: <c>Grpc</c> (default) or <c>HttpProtobuf</c>.
    /// <para>
    /// Use <c>HttpProtobuf</c> when the collector sits behind an HTTP reverse
    /// proxy or when gRPC is not supported (e.g. Azure App Service).
    /// </para>
    /// </summary>
    public OtlpExportProtocol OtlpProtocol { get; init; } = OtlpExportProtocol.Grpc;

    /// <summary>
    /// Optional HTTP headers sent with every OTLP request, formatted as a
    /// comma-separated <c>key=value</c> string.
    /// Required by most SaaS backends for authentication.
    /// <example>
    /// Honeycomb: <c>"x-honeycomb-team=api-key,x-honeycomb-dataset=inventory"</c><br/>
    /// Datadog  : <c>"DD-API-KEY=your-key"</c>
    /// </example>
    /// Store the value in a secret manager or environment variable — never
    /// commit credentials to source control.
    /// </summary>
    public string? OtlpHeaders { get; init; }

    // ── Sampling ──────────────────────────────────────────────────────────────
    // Uncomment when configuring probabilistic sampling.
    //
    // public double SamplingRatio { get; init; } = 1.0;
}
