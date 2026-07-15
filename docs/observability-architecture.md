# Observability Architecture

OpenTelemetry (OTel) foundation for the InventoryManagement service.  
This document covers the design decisions, key concepts, and the plan for incremental instrumentation.

---

## Table of Contents

1. [Overview](#overview)
2. [Package Inventory](#package-inventory)
3. [Architecture Layers](#architecture-layers)
4. [Key Concepts](#key-concepts)
   - [ActivitySource (Distributed Tracing)](#activitysource-distributed-tracing)
   - [Meter (Metrics)](#meter-metrics)
   - [Resource](#resource)
5. [HTTP Request Lifecycle](#http-request-lifecycle)
6. [Generated Spans](#generated-spans)
   - [Auto-captured Span Attributes](#auto-captured-span-attributes)
   - [Enriched Span Attributes](#enriched-span-attributes)
   - [Exception Capture](#exception-capture)
7. [Configuration](#configuration)
8. [File Map](#file-map)
9. [Future Instrumentation Plan](#future-instrumentation-plan)
10. [Adding a Custom Span](#adding-a-custom-span)
11. [Adding a Custom Metric](#adding-a-custom-metric)

---

## Overview

The observability layer follows OpenTelemetry's three signal model:

| Signal    | Purpose                                           | Status         |
|-----------|---------------------------------------------------|----------------|
| **Traces**  | Distributed request tracing (spans, context propagation) | ✅ HTTP pipeline instrumented |
| **Metrics** | Numeric measurements over time (counters, histograms, gauges) | ✅ Runtime + HTTP metrics active |
| **Logs**    | Structured log records enriched with trace context | ✅ OTel log pipeline wired |

No telemetry is exported to an external backend yet.  
Development builds emit traces and metrics to the console (controlled by `EnableConsoleExporter`).

---

## Package Inventory

All OTel packages are pinned to **1.16.0** and referenced from `InventoryManagement.Infrastructure`:

| Package | Purpose |
|---------|---------|
| `OpenTelemetry.Extensions.Hosting` | Integrates OTel SDK with the .NET generic host lifecycle (`AddOpenTelemetry()`) |
| `OpenTelemetry.Instrumentation.AspNetCore` | Auto-instruments incoming HTTP requests → produces spans for every controller action |
| `OpenTelemetry.Instrumentation.Runtime` | Emits .NET runtime metrics: GC collections, ThreadPool queue length, JIT compilations, memory allocations |
| `OpenTelemetry.Exporter.Console` | Human-readable console output for dev/debug — enabled only when `EnableConsoleExporter: true` |

`System.Diagnostics.ActivitySource` and `System.Diagnostics.Metrics.Meter` are part of the .NET 8 BCL — no extra package is required in the Application layer.

---

## Architecture Layers

```
┌──────────────────────────────────────────────────────────────────┐
│  Application layer  (InventoryManagement.Application)            │
│                                                                  │
│  Common/Observability/Telemetry.cs                               │
│    · static ActivitySource  — "InventoryManagement"              │
│    · static Meter           — "InventoryManagement"              │
│    · ServiceName / ServiceVersion constants                      │
│                                                                  │
│  No dependency on OpenTelemetry SDK.                             │
│  Uses only BCL System.Diagnostics types.                         │
└──────────────────────────┬───────────────────────────────────────┘
                           │ references
┌──────────────────────────▼───────────────────────────────────────┐
│  Infrastructure layer  (InventoryManagement.Infrastructure)      │
│                                                                  │
│  Observability/ObservabilitySettings.cs  — Options Pattern       │
│  Observability/ObservabilityExtensions.cs                        │
│    · AddObservability(IServiceCollection, IConfiguration)        │
│        ├─ ConfigureResource(ServiceName, ServiceVersion, Env)    │
│        ├─ WithTracing  → AddTracing(settings)                    │
│        ├─ WithMetrics  → AddMetrics(settings)                    │
│        └─ WithLogging  → AddObservabilityLogging(settings)       │
└──────────────────────────────────────────────────────────────────┘
```

**Principle**: Application defines *what* is instrumented (the `ActivitySource` and `Meter` instances).  
Infrastructure defines *how* telemetry is collected and exported (SDK, exporters, samplers).  
This prevents OpenTelemetry SDK packages from leaking into the Application or Domain layers.

---

## Key Concepts

### ActivitySource (Distributed Tracing)

`Telemetry.ActivitySource` is the entry-point for creating **spans** (called `Activity` in .NET).

A span represents a unit of work: a handler execution, an external call, a database query.  
Spans carry:
- A name and start/end timestamps
- Key-value **tags** (searchable attributes)
- **Events** (timestamped log-like messages within a span)
- A **status** (Unset / Ok / Error)
- A **parent span ID** that links spans into a distributed trace tree

The OTel SDK subscribes to this `ActivitySource` via `AddSource(Telemetry.ServiceName)` and
routes the resulting spans to the configured exporters.

### Meter (Metrics)

`Telemetry.Meter` is the factory for creating metric instruments:

| Instrument | .NET type | Use case |
|-----------|-----------|---------|
| `Counter<T>` | `CreateCounter<T>()` | Total count of events (orders created, cache hits) |
| `Histogram<T>` | `CreateHistogram<T>()` | Distribution of values (request duration, payload size) |
| `ObservableGauge<T>` | `CreateObservableGauge<T>()` | Snapshot value polled at collection time (queue depth) |
| `UpDownCounter<T>` | `CreateUpDownCounter<T>()` | Value that can increase and decrease (active connections) |

The OTel SDK subscribes to this `Meter` via `AddMeter(Telemetry.ServiceName)`.

### Resource

A **Resource** is a set of static attributes that identify the origin of telemetry.  
Configured once in `AddObservability()` via `ConfigureResource()` and inherited by all three signal pipelines.

| Attribute | Source | Example |
|-----------|--------|---------|
| `service.name` | `ObservabilitySettings.ServiceName` | `InventoryManagement` |
| `service.version` | `ObservabilitySettings.ServiceVersion` | `1.0.0` |
| `deployment.environment` | `ObservabilitySettings.Environment` | `Production` |

---

## HTTP Request Lifecycle

Every non-excluded incoming HTTP request passes through the following observability pipeline:

```
Browser / API Client
       │
       │  HTTP Request (W3C TraceContext headers propagated if present)
       ▼
┌──────────────────────────────────────────────────────────────────────┐
│ ASP.NET Core Middleware Pipeline                                      │
│                                                                      │
│  UseExceptionHandler  ◄──── catches exceptions, fires               │
│       │                     HandledException diagnostic event        │
│       ▼                                                              │
│  UseHttpsRedirection                                                 │
│       │                                                              │
│  UseRouting                                                          │
│       │                                                              │
│  UseAuthorization                                                    │
│       │                                                              │
│  MapControllers  ──────────── Controller action executes            │
│                                        │                            │
│                                        ▼                            │
│                               MediatR pipeline                       │
│                               (handler, behaviors)                   │
└──────────────────────────────────────────────────────────────────────┘
       │
       │ DiagnosticSource events
       ▼
┌──────────────────────────────────────────────────────────────────────┐
│ OTel ASP.NET Core Instrumentation                                    │
│                                                                      │
│  HttpRequestIn.Start  → creates Activity (span), sets W3C context   │
│  HttpRequestIn.Stop   → ends Activity, records status + duration     │
│  HandledException     → records exception event (RecordException)   │
│  UnhandledException   → records exception event (RecordException)   │
└──────────────────────────────────────────────────────────────────────┘
       │
       ▼
  Configured Exporters
  (console in dev; OTLP/Prometheus in future)
```

**Filter**: spans are NOT created for `/health` and `/metrics` paths — these produce high-frequency identical traces that inflate storage and obscure signal.

---

## Generated Spans

Each instrumented HTTP request produces **one root span** named after the HTTP method and route template, e.g.:

```
GET /api/v1/products/{productId}
```

Span status is set to `Error` for 5xx responses. 4xx responses (client errors handled by `ExceptionHandlingMiddleware`) keep status `Unset` — they represent expected domain outcomes, not service failures.

### Auto-captured Span Attributes

These are set by `OpenTelemetry.Instrumentation.AspNetCore` per the [OTel HTTP Semantic Conventions](https://opentelemetry.io/docs/specs/semconv/http/http-spans/):

| Attribute | Example | Description |
|-----------|---------|-------------|
| `http.request.method` | `GET` | HTTP verb |
| `http.route` | `/api/v1/products/{productId}` | Matched route template (not the actual URL) |
| `http.response.status_code` | `200` | HTTP response status |
| `url.scheme` | `https` | Request scheme |
| `url.path` | `/api/v1/products/abc` | Request path |
| `server.address` | `localhost` | Server hostname |
| `server.port` | `443` | Server port |
| `network.protocol.version` | `1.1` | HTTP version |

Span **duration** (start → stop timestamps) equals the total server-side processing time for the request.

### Enriched Span Attributes

These are added by the `EnrichWithHttpRequest` and `EnrichWithException` callbacks in `AddTracing`:

| Attribute | Source | Description |
|-----------|--------|-------------|
| `user_agent.original` | `User-Agent` request header | Raw browser/client user agent string |
| `client.address` | `X-Forwarded-For` → `RemoteIpAddress` | Client IP address; honours reverse-proxy header |
| `exception.type` | `exception.GetType().FullName` | Fully qualified exception class name as a **span tag** |

`exception.type` is promoted to a span **tag** (not just a span event attribute) so it can be used in filter queries in backends like Jaeger, Grafana Tempo, and Honeycomb.

### Exception Capture

`RecordException = true` records exception details as a **span event** named `exception` with these attributes:

| Event attribute | Example |
|----------------|---------|
| `exception.type` | `InventoryManagement.Application.Exceptions.NotFoundException` |
| `exception.message` | `Product with id 'abc' was not found.` |
| `exception.stacktrace` | Full stack trace |

Exceptions handled by `ExceptionHandlingMiddleware` (via `IExceptionHandler`) are recorded through the `Microsoft.AspNetCore.Diagnostics.HandledException` `DiagnosticSource` event — OTel captures these the same way as unhandled exceptions.

---

## Configuration

`appsettings.json` (base — production defaults):

```json
"Observability": {
  "ServiceName": "InventoryManagement",
  "ServiceVersion": "1.0.0",
  "Environment": "Production",
  "EnableConsoleExporter": false
}
```

`appsettings.Development.json` (local override):

```json
"Observability": {
  "Environment": "Development",
  "EnableConsoleExporter": true
}
```

`ObservabilitySettings` properties are bound via the Options Pattern and validated at startup.

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| `ServiceName` | `string` | `"InventoryManagement"` | OTel `service.name` resource attribute |
| `ServiceVersion` | `string` | `"1.0.0"` | OTel `service.version` resource attribute |
| `Environment` | `string` | `"Development"` | OTel `deployment.environment` resource attribute |
| `EnableConsoleExporter` | `bool` | `false` | Attaches console exporter to tracing and metrics |

---

## File Map

```
src/
├── InventoryManagement.Application/
│   └── Common/
│       └── Observability/
│           └── Telemetry.cs                 ← ActivitySource + Meter (BCL only)
│
└── InventoryManagement.Infrastructure/
    ├── Observability/
    │   ├── ObservabilitySettings.cs         ← Strongly-typed config (Options Pattern)
    │   └── ObservabilityExtensions.cs       ← AddObservability, AddTracing, AddMetrics
    └── DependencyInjection.cs               ← calls services.AddObservability(configuration)

src/InventoryManagement.API/
├── appsettings.json                         ← "Observability" section (production defaults)
└── appsettings.Development.json             ← EnableConsoleExporter: true

docs/
└── observability-architecture.md            ← this file
```

---

## Future Instrumentation Plan

Instrumentation should be added incrementally as each component is production-ready.

### ✅ Phase 1 — HTTP Pipeline (complete)

| Component | Status | Notes |
|-----------|--------|-------|
| ASP.NET Core request tracing | ✅ Done | `AddAspNetCoreInstrumentation` with `RecordException`, enrichment callbacks |
| .NET runtime metrics | ✅ Done | `AddRuntimeInstrumentation` (GC, ThreadPool, JIT) |
| ASP.NET Core metrics | ✅ Done | `AddAspNetCoreInstrumentation` on meter provider |
| OTel log pipeline | ✅ Done | `WithLogging` wired; awaiting exporter |

### Phase 2 — Application Instrumentation

| Component | Package | Configuration point |
|-----------|---------|-------------------|
| MediatR handlers | Manual — `TracingBehavior<TRequest, TResponse>` | New pipeline behavior in Application; no new package |
| EF Core queries | `OpenTelemetry.Instrumentation.EntityFrameworkCore` | `.AddEntityFrameworkCoreInstrumentation()` in `AddTracing` |
| Redis cache operations | `OpenTelemetry.Instrumentation.StackExchangeRedis` | `.AddRedisInstrumentation(connectionMultiplexer)` in `AddTracing` |
| HttpClient outbound calls | `OpenTelemetry.Instrumentation.Http` | `.AddHttpClientInstrumentation()` in `AddTracing` |

**Recommended next step**: `TracingBehavior` — it requires no new package, produces high-value per-command spans, and is a child of the existing HTTP span, giving full end-to-end traces from request to handler.

### Phase 3 — Export to Backend

Uncomment the relevant sections in `ObservabilityExtensions.cs` after adding these packages:

| Backend | Package | Endpoint setting |
|---------|---------|-----------------|
| Jaeger / Grafana Tempo / Honeycomb | `OpenTelemetry.Exporter.OpenTelemetryProtocol` | `OtlpEndpoint` in `ObservabilitySettings` |
| Prometheus | `OpenTelemetry.Exporter.Prometheus.AspNetCore` | `app.UseOpenTelemetryPrometheusScrapingEndpoint()` |

### Phase 4 — Sampling

For high-throughput production workloads, replace always-on sampling:

```csharp
// In AddTracing(), after adding sources:
.SetSampler(new ParentBasedSampler(
    new TraceIdRatioBasedSampler(settings.SamplingRatio)));
```

Add `SamplingRatio` to `ObservabilitySettings` (commented-out property is already present).

---

## Adding a Custom Span

```csharp
using InventoryManagement.Application.Common.Observability;
using System.Diagnostics;

// In a handler or service:
using var activity = Telemetry.ActivitySource.StartActivity("CreateProduct");

// Attach searchable context to the span
activity?.SetTag("product.name", command.Name);
activity?.SetTag("product.sku", command.Sku);

// Record an event inside the span
activity?.AddEvent(new ActivityEvent("ValidationPassed"));

// Mark as error if an exception occurs
activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
```

Spans are automatically parented to the active ASP.NET Core request span (propagated via W3C TraceContext headers).

---

## Adding a Custom Metric

```csharp
using InventoryManagement.Application.Common.Observability;

// Declare instruments as static fields (instruments are cheap to create once):
private static readonly Counter<long> _productsCreated =
    Telemetry.Meter.CreateCounter<long>(
        name: "inventory.products.created",
        unit: "{products}",
        description: "Total number of products created.");

private static readonly Histogram<double> _stockAdjustmentValue =
    Telemetry.Meter.CreateHistogram<double>(
        name: "inventory.stock.adjustment_value",
        unit: "USD",
        description: "Distribution of stock adjustment monetary values.");

// Record measurements with optional tags:
_productsCreated.Add(1, new KeyValuePair<string, object?>("product.category", categoryName));
_stockAdjustmentValue.Record(amount, new KeyValuePair<string, object?>("direction", "increase"));
```

Instrument name convention: `{domain}.{noun}.{verb_or_state}` in snake_case, e.g. `inventory.orders.created`.
