# Structured Logging

Logging is implemented with [Serilog](https://serilog.net/) as the back-end
provider wired through `Microsoft.Extensions.Logging.ILogger<T>`.

---

## Architecture

```
Application layer (ILogger<T> — MEL Abstractions only)
         │
         │  zero Serilog references
         ▼
Microsoft.Extensions.Logging pipeline
         │
         │  Serilog.Extensions.Logging (MEL → Serilog bridge)
         ▼
Serilog core
         │
         ├── Console sink    (all environments)
         └── File sink       (non-test environments only)
```

**Key constraint**: The `Application` project has _no_ Serilog dependency.
It uses `ILogger<T>` and `ILogger.BeginScope(Dictionary<string, object?>)` —
both from `Microsoft.Extensions.Logging.Abstractions`.  The Serilog bridge
(`Serilog.Extensions.Logging`) translates scope dictionaries into structured
log properties automatically.

---

## Sinks

| Sink    | Format      | Enabled                     | Config location              |
|---------|-------------|-----------------------------|-----------------------------|
| Console | Text        | Always                      | `appsettings.json` WriteTo  |
| File    | JSON (NDJL) | All environments except `Testing` | `Serilog:File` in appsettings |

The rolling-file sink uses `Serilog.Formatting.Json.JsonFormatter` to write
newline-delimited JSON — one log event per line — making the log files easy to
ingest with log-management platforms (Elasticsearch / Kibana, Datadog, etc.).

The file sink is **disabled in the `Testing` environment** in code (inside
`LoggingExtensions.AddSerilogLogging`) so test runs never write log files to the
project directory.

---

## Minimum Log Levels

### Production (`appsettings.json`)

| Namespace                           | Level       |
|-------------------------------------|-------------|
| Default                             | Information |
| Microsoft.*                         | Warning     |
| Microsoft.AspNetCore.*              | Warning     |
| Microsoft.EntityFrameworkCore.*     | Warning     |
| System.*                            | Warning     |

### Development (`appsettings.Development.json`)

| Namespace                           | Level       |
|-------------------------------------|-------------|
| Default                             | Debug       |
| Microsoft.*                         | Information |
| Microsoft.AspNetCore.*              | Information |
| Microsoft.EntityFrameworkCore.*     | Warning     |
| System.*                            | Warning     |

### Testing (`appsettings.Testing.json`)

| Namespace | Level   |
|-----------|---------|
| Default   | Warning |

---

## Enrichers

Every log event is automatically enriched with:

| Property         | Source                          | Notes                                      |
|------------------|---------------------------------|--------------------------------------------|
| `CorrelationId`  | `CorrelationIdMiddleware`       | From `X-Correlation-ID` header or new GUID |
| `RequestId`      | `CorrelationIdMiddleware`       | ASP.NET Core `TraceIdentifier`             |
| `MachineName`    | `Serilog.Enrichers.Environment` | OS hostname                                |
| `EnvironmentName`| `Serilog.Enrichers.Environment` | `ASPNETCORE_ENVIRONMENT` value             |
| `Application`    | `LoggingExtensions`             | From `Observability:ServiceName` config    |
| `RequestName`    | `LoggingBehavior` (`BeginScope`)| MediatR request class name                 |
| `RequestType`    | `LoggingBehavior` (`BeginScope`)| Fully-qualified MediatR request type       |
| `UserId`         | `LoggingBehavior` (`BeginScope`)| `ICurrentUser.UserId` (null if anonymous)  |
| `UserName`       | `LoggingBehavior` (`BeginScope`)| `ICurrentUser.UserName` (null if anonymous)|
| `RequestHost`    | `UseSerilogRequestLogging`      | HTTP Host header                           |
| `RequestScheme`  | `UseSerilogRequestLogging`      | `http` or `https`                          |

---

## Correlation ID

`CorrelationIdMiddleware` (registered first in the middleware pipeline) manages
correlation context:

1. **Inbound**: reads `X-Correlation-ID` request header; generates a new
   32-character GUID hex if absent.
2. **LogContext**: pushes `CorrelationId` and `RequestId` into Serilog's
   `LogContext` so every log event emitted within the request scope carries them.
3. **Outbound**: echoes the final `X-Correlation-ID` value in the response
   headers so clients can quote it when reporting issues.
4. **HttpContext.Items**: exposes the value as `HttpContext.Items["CorrelationId"]`
   for downstream middleware / controllers that need programmatic access.

---

## HTTP Request Log (UseSerilogRequestLogging)

A single structured log event is emitted for each HTTP request with:

| Property        | Example               |
|-----------------|-----------------------|
| `RequestMethod` | `POST`                |
| `RequestPath`   | `/api/v1/products`    |
| `StatusCode`    | `201`                 |
| `Elapsed`       | `47.3` (ms)           |
| `RequestHost`   | `localhost:7001`      |
| `RequestScheme` | `https`               |
| `UserId`        | `abc123` (if authed)  |

### Level mapping

| Condition          | Level       |
|--------------------|-------------|
| Exception raised   | Error       |
| Status ≥ 500       | Error       |
| Status 400–499     | Warning     |
| Path `/health*`    | Verbose     |
| Everything else    | Information |

Health-check paths are logged at `Verbose` (which is filtered out at the
default `Information` minimum level) to prevent Kubernetes liveness/readiness
probes from flooding logs.

---

## LoggingBehavior (MediatR Pipeline)

`LoggingBehavior<TRequest, TResponse>` sits early in the MediatR pipeline:

```
UnhandledExceptionBehavior
  └─ TelemetryBehavior
       └─ MetricsBehavior
            └─ LoggingBehavior  ◄─── here
                 └─ PerformanceBehavior
                      └─ AuthorizationBehavior
                           └─ ValidationBehavior
                                └─ CachingBehavior
                                     └─ Handler
```

For each request it:
1. Opens an `ILogger.BeginScope` with `RequestName`, `RequestType`, `UserId`,
   `UserName` — these appear in all log events from nested handlers.
2. Logs `Handling {RequestName}` at `Information` on entry.
3. Logs `Handled {RequestName} in {ElapsedMs}ms` at `Information` on success.
4. Logs `Warning` with elapsed time and exception type on any exception
   (then rethrows — the exception continues up to `UnhandledExceptionBehavior`).

---

## ExceptionHandlingMiddleware

`ExceptionHandlingMiddleware` (the `IExceptionHandler` implementation) now logs
every exception before writing the ProblemDetails response:

| Status    | Log level | What is logged                             |
|-----------|-----------|--------------------------------------------|
| 500+      | Error     | Full exception including stack trace       |
| 4xx       | Debug     | Exception type, status code, and message  |

4xx exceptions are logged at `Debug` (visible in Development, filtered in
production) because `UseSerilogRequestLogging` already records a `Warning`-level
request event for every 400–499 response — no duplication needed in production.

---

## Security Notes

- Exception messages are **never** included in HTTP responses for 500 errors in
  non-development environments (handled by `ExceptionHandlingMiddleware.ResolveDetail`).
- Credentials, connection strings, and tokens are **not logged** anywhere.
- The `CorrelationIdMiddleware` caps accepted header values at 128 characters to
  prevent oversized headers from polluting log storage.
- Log files are excluded from test runs to avoid inadvertent credential exposure
  on CI machines where logs might be archived.

---

## Configuration Reference

```jsonc
// appsettings.json — production defaults
{
  "Serilog": {
    // Serilog assembly names to load for sink configuration
    "Using": [ "Serilog.Sinks.Console", "Serilog.Enrichers.Environment" ],

    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft":                     "Warning",
        "Microsoft.AspNetCore":          "Warning",
        "Microsoft.EntityFrameworkCore": "Warning",
        "System":                        "Warning"
      }
    },

    // Console sink configured here; File sink configured in code
    // (to allow environment-based conditional activation)
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}"
        }
      }
    ],

    // Enrichers activated from configuration
    "Enrich": [ "FromLogContext", "WithMachineName", "WithEnvironmentName" ],

    // Static properties added to every event
    "Properties": { "Application": "InventoryManagement" },

    // File sink parameters — read by LoggingExtensions.AddSerilogLogging
    "File": {
      "Path":                   "logs/inventory-.json",
      "RetainedFileCountLimit": 14
    }
  }
}
```

---

## Adding Log Sinks

To add a new sink (e.g. Elasticsearch):

1. Add the NuGet package to `InventoryManagement.API.csproj`.
2. In `LoggingExtensions.AddSerilogLogging`, call the appropriate
   `loggerConfig.WriteTo.*` method, gated on an environment check if needed.
3. Add connection details to `appsettings.json` under a new key
   (e.g. `"Serilog:Elasticsearch:Url"`).

No changes are needed in `Application` or `Domain` projects.
