using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Reflection;

namespace InventoryManagement.Application.Common.Observability;

/// <summary>
/// Central observability constants and instrumentation sources for the
/// InventoryManagement application.
///
/// <para>
/// This class defines the shared <see cref="ActivitySource"/> and <see cref="Meter"/>
/// instances used across the codebase to create distributed traces and custom metrics.
/// </para>
///
/// <para>
/// Both are registered with the OpenTelemetry SDK at startup via
/// <c>AddSource(Telemetry.ServiceName)</c> and <c>AddMeter(Telemetry.ServiceName)</c>
/// in <c>Infrastructure/Observability/ObservabilityExtensions.cs</c>.
/// </para>
///
/// <para>
/// Usage — creating a span in application code:
/// <code>
/// using var activity = Telemetry.ActivitySource.StartActivity("OperationName");
/// activity?.SetTag("inventory.product_id", productId);
/// </code>
/// </para>
///
/// <para>
/// Usage — recording a metric:
/// <code>
/// private static readonly Counter&lt;long&gt; _ordersCreated =
///     Telemetry.Meter.CreateCounter&lt;long&gt;("inventory.orders.created");
///
/// _ordersCreated.Add(1, new("product.id", productId));
/// </code>
/// </para>
/// </summary>
public static class Telemetry
{
    /// <summary>
    /// Logical name of this service, used as the <see cref="ActivitySource"/>
    /// and <see cref="Meter"/> name and as the OTel resource <c>service.name</c>.
    /// </summary>
    public const string ServiceName = "InventoryManagement";

    /// <summary>
    /// Service version derived from the Application assembly's informational version,
    /// falling back to <c>"1.0.0"</c> if the attribute is absent.
    /// </summary>
    public static readonly string ServiceVersion =
        typeof(Telemetry).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            ?? "1.0.0";

    /// <summary>
    /// The application-wide <see cref="ActivitySource"/> for distributed tracing.
    /// Use this to create spans (activities) for custom operations.
    /// </summary>
    /// <remarks>
    /// The OTel SDK subscribes to this source when
    /// <c>tracerProviderBuilder.AddSource(Telemetry.ServiceName)</c> is called
    /// during startup in <see cref="Infrastructure.Observability"/>.
    /// </remarks>
    public static readonly ActivitySource ActivitySource =
        new(ServiceName, ServiceVersion);

    /// <summary>
    /// The application-wide <see cref="Meter"/> for custom metrics.
    /// Use this to create counters, histograms, and gauges.
    /// </summary>
    /// <remarks>
    /// The OTel SDK subscribes to this meter when
    /// <c>meterProviderBuilder.AddMeter(Telemetry.ServiceName)</c> is called
    /// during startup in <see cref="Infrastructure.Observability"/>.
    /// </remarks>
    public static readonly Meter Meter =
        new(ServiceName, ServiceVersion);
}
