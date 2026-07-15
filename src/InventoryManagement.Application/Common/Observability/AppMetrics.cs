using System.Diagnostics.Metrics;

namespace InventoryManagement.Application.Common.Observability;

/// <summary>
/// Business-domain metric instruments for the Inventory Management service.
///
/// <para>
/// All instruments are created once at class initialisation time using
/// <see cref="Telemetry.Meter"/>. Declaring them as <see langword="static"/>
/// <see langword="readonly"/> fields ensures a single allocation per process
/// with zero overhead on the hot path.
/// </para>
///
/// <para>
/// The class depends only on BCL types (<see cref="System.Diagnostics.Metrics"/>)
/// so no OpenTelemetry package reference is required in the Application layer.
/// The OTel SDK picks up the instruments at runtime through
/// <c>AddMeter(Telemetry.ServiceName)</c> in <c>ObservabilityExtensions</c>.
/// </para>
/// </summary>
public static class AppMetrics
{
    // ── Entity creation counters ──────────────────────────────────────────────

    /// <summary>Total number of products successfully created.</summary>
    public static readonly Counter<long> ProductsCreated =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.products.created",
            unit:        "{products}",
            description: "Total number of products successfully created.");

    /// <summary>Total number of suppliers successfully created.</summary>
    public static readonly Counter<long> SuppliersCreated =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.suppliers.created",
            unit:        "{suppliers}",
            description: "Total number of suppliers successfully created.");

    /// <summary>Total number of categories successfully created.</summary>
    public static readonly Counter<long> CategoriesCreated =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.categories.created",
            unit:        "{categories}",
            description: "Total number of categories successfully created.");

    // ── Stock movement counters ───────────────────────────────────────────────

    /// <summary>Total units added to stock via StockIn or positive adjustments.</summary>
    public static readonly Counter<long> StockIn =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.stock.in",
            unit:        "{units}",
            description: "Total units added to stock.");

    /// <summary>Total units removed from stock via StockOut or negative adjustments.</summary>
    public static readonly Counter<long> StockOut =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.stock.out",
            unit:        "{units}",
            description: "Total units removed from stock.");

    // ── Cache counters ────────────────────────────────────────────────────────

    /// <summary>Total Redis cache hits.</summary>
    public static readonly Counter<long> CacheHits =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.cache.hits",
            unit:        "{hits}",
            description: "Total Redis cache hits.");

    /// <summary>Total Redis cache misses.</summary>
    public static readonly Counter<long> CacheMisses =
        Telemetry.Meter.CreateCounter<long>(
            name:        "inventory.cache.misses",
            unit:        "{misses}",
            description: "Total Redis cache misses.");

    // ── Duration histograms ───────────────────────────────────────────────────

    /// <summary>
    /// Wall-clock execution duration of MediatR queries in milliseconds.
    /// Includes cache lookup time so cache hits appear as fast queries.
    /// Tagged with <c>mediator.request_name</c> for per-query percentile analysis.
    /// </summary>
    public static readonly Histogram<double> QueryDuration =
        Telemetry.Meter.CreateHistogram<double>(
            name:        "inventory.query.duration",
            unit:        "ms",
            description: "Execution duration of MediatR queries in milliseconds.");

    /// <summary>
    /// Wall-clock execution duration of MediatR commands in milliseconds.
    /// Covers the full inner pipeline (auth, validation, handler, persistence).
    /// Tagged with <c>mediator.request_name</c> for per-command percentile analysis.
    /// </summary>
    public static readonly Histogram<double> CommandDuration =
        Telemetry.Meter.CreateHistogram<double>(
            name:        "inventory.command.duration",
            unit:        "ms",
            description: "Execution duration of MediatR commands in milliseconds.");
}
