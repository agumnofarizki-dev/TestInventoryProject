# Background Jobs

## Overview

The inventory management service uses **ASP.NET Core `BackgroundService`** for periodic background processing.  No third-party scheduler libraries (Hangfire, Quartz.NET) are used.

Two jobs are registered at startup and run for the lifetime of the host process:

| Job | Default interval | Purpose |
|-----|-----------------|---------|
| `CacheCleanup` | 60 minutes | Removes stale cache entries by prefix |
| `LowStockMonitoring` | 30 minutes | Queries products at or below their low-stock threshold and logs a summary |

---

## Architecture

### Class hierarchy

```
BackgroundService (Microsoft.Extensions.Hosting)
  └── BackgroundJobBase  (abstract — shared loop, OTel, logging, status tracking)
        ├── CacheCleanupBackgroundService
        └── LowStockMonitoringBackgroundService
```

### `BackgroundJobBase`

The abstract base class provides the execution loop so that derived classes implement only the business logic via a single method:

```csharp
protected abstract Task ExecuteJobAsync(CancellationToken cancellationToken);
```

Every execution:

1. Starts an **OpenTelemetry span** via `Telemetry.ActivitySource.StartActivity("BackgroundJob.<JobName>")`.
2. Calls `ExecuteJobAsync(stoppingToken)`.
3. **Logs** the outcome (start, completion + elapsed time, or error) via `ILogger<T>`.
4. Records the outcome in `BackgroundJobStatusTracker` (used by the health check).
5. **Catches all exceptions** and logs them at `Error` — the loop continues, so a transient failure in one tick does not stop the job permanently.
6. Propagates `OperationCanceledException` from the stopping token cleanly (does not log as an error, breaks the loop).

### Startup delay

Both jobs wait `InitialDelaySeconds` (default: 15 s) before their first execution. This prevents premature database or Redis access while EF Core migrations are still running or the Redis connection is being established.

---

## Configuration

Add the section to `appsettings.json` (or any environment-specific override):

```json
"BackgroundJobs": {
  "CacheCleanupIntervalMinutes":  60,
  "LowStockCheckIntervalMinutes": 30,
  "InitialDelaySeconds":          15
}
```

The options are bound to `BackgroundJobSettings` via the Options Pattern and validated at startup.

| Key | Type | Default | Description |
|-----|------|---------|-------------|
| `CacheCleanupIntervalMinutes` | `int` | `60` | Minutes between cache cleanup executions |
| `LowStockCheckIntervalMinutes` | `int` | `30` | Minutes between low-stock monitoring checks |
| `InitialDelaySeconds` | `int` | `15` | Seconds to wait before the first execution after startup |

---

## Jobs

### `CacheCleanupBackgroundService`

**Purpose:** Remove stale distributed-cache entries that may have survived beyond their useful life.

**Current state:** Placeholder implementation. The job calls `ICacheService.RemoveByPrefixAsync("Dashboard:", ...)` to clear time-windowed dashboard aggregates that rarely receive explicit invalidation from command handlers.

Additional prefixes (e.g. `"Products:"`) are commented out and can be enabled once a reviewed eviction policy is agreed.

**Scope:** Resolves `ICacheService` from a new `IServiceScopeFactory` scope per execution.

**Future:** Replace the placeholder logic with a proper eviction strategy (LRU audit, orphaned-key detection, TTL reporting).

---

### `LowStockMonitoringBackgroundService`

**Purpose:** Periodically query the database for products whose `CurrentStock <= LowStockThreshold` and log a summary.

**Behaviour:**
- If no products are below threshold → logs `Information`: *"LowStockMonitoring: no products below threshold — inventory is healthy"*
- If products are below threshold:
  - Logs `Warning` with the count: *"LowStockMonitoring: N product(s) at or below threshold"*
  - Logs individual product details at `Debug` (ProductId, Name, SKU, stock levels)
  - Logs the top 5 most critical items at `Warning` for immediate visibility

**Query:**
```csharp
context.Products
    .AsNoTracking()
    .Where(p => !p.IsDeleted && p.CurrentStock <= p.LowStockThreshold)
    .OrderBy(p => p.CurrentStock)
    .ThenBy(p => p.Name)
```

**Scope:** Resolves `IApplicationDbContext` from a new `IServiceScopeFactory` scope per execution (required because `IApplicationDbContext` is scoped, but `BackgroundService` is a singleton).

**Does NOT:** send emails, push notifications, or Slack messages. Notification delivery is a future responsibility to be added here or delegated to a dedicated notification service.

---

## Health Check

`BackgroundJobsHealthCheck` (implements `IHealthCheck`) is registered in the ASP.NET Core health-check pipeline with the tag `background-jobs`.

| Status | Condition |
|--------|-----------|
| `Healthy` | All monitored jobs have run at least once, the most-recent execution succeeded, and the last run was within 2× the configured interval + 60 s buffer |
| `Degraded` | One or more jobs have never run (expected during startup) OR a job's last run was overdue |
| `Unhealthy` | One or more jobs failed their most-recent execution |

The check deliberately never returns `Unhealthy` for jobs that have not yet run. Returning `Unhealthy` on startup would cause readiness probes to fail before the host has executed its first tick, which is incorrect.

### Endpoints

The check appears in `GET /health` (all checks). It is tagged `background-jobs` and does **not** carry the `ready` tag, so it does not affect the readiness probe at `GET /health/ready`.

---

## Dependency injection

All registrations are performed in `BackgroundJobExtensions.AddBackgroundJobs(services, configuration)`, called from `Infrastructure.DependencyInjection.AddInfrastructure`.

```csharp
// Infrastructure/DependencyInjection.cs
services.AddBackgroundJobs(configuration);
```

`BackgroundJobExtensions.AddBackgroundJobs` registers:
- `BackgroundJobSettings` via `IOptions<>` (Options Pattern)
- `BackgroundJobStatusTracker` as **singleton**
- `BackgroundJobsHealthCheck` as **transient**
- `CacheCleanupBackgroundService` as `IHostedService`
- `LowStockMonitoringBackgroundService` as `IHostedService`

The health-check `.AddCheck<BackgroundJobsHealthCheck>(...)` call lives in `HealthCheckExtensions.AddHealthChecksExtension` in the API project so that all health checks are configured in one place.

---

## OTel spans

Each execution creates an `Activity` with:
- Name: `BackgroundJob.<JobName>`
- Kind: `Internal`
- Tags: `job.name`, `job.interval` (seconds), `job.elapsed_ms`
- On error: `exception.type`, `exception.message`
- Status: `Ok` on success, `Error` on exception

---

## Unit tests

Tests live in `tests/InventoryManagement.Application.UnitTests/BackgroundJobs/`.

| File | Coverage |
|------|----------|
| `CacheCleanupBackgroundServiceTests.cs` | Job execution, dependency calls, status recording, cancellation, logging |
| `LowStockMonitoringBackgroundServiceTests.cs` | No-low-stock path, low-stock logging, exception propagation, cancellation |
| `BackgroundJobsHealthTests.cs` | `BackgroundJobStatusTracker` (record, get, thread safety) + `BackgroundJobsHealthCheck` (Healthy / Degraded / Unhealthy scenarios) |

`ExecuteJobAsync` is invoked directly via reflection in the unit tests so that assertions can target observable side-effects without waiting for timer delays.

---

## Adding a new background job

1. Add the new interval setting to `BackgroundJobSettings`.
2. Create `MyNewBackgroundService : BackgroundJobBase` in `Infrastructure/BackgroundJobs/`.
3. Register `services.AddHostedService<MyNewBackgroundService>()` in `BackgroundJobExtensions.AddBackgroundJobs`.
4. Add the job name to `BackgroundJobsHealthCheck.MonitoredJobs` and add its `GetMaxInterval` branch.
5. Add unit tests in `tests/.../BackgroundJobs/`.
