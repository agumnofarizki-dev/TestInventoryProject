# Logging

Structured logging utilities, log message constants, and any Application-layer
logging pipeline behaviour beyond what `Behaviors/LoggingBehavior.cs` provides.

## Planned contents

```
Logging/
├── LogMessages.cs              ← compile-time log message definitions (LoggerMessage.Define)
└── PerformanceBehavior.cs      ← dedicated slow-request MediatR behaviour (if split out)
```

## Why compile-time log messages

`LoggerMessage.Define` (or `[LoggerMessage]` source generators) produce
high-performance, allocation-free logging calls. Hard-coded strings in
`_logger.LogInformation("...")` calls allocate on every invocation; source-
generated message definitions do not.

```csharp
// Planned — LogMessages.cs
public static partial class LogMessages
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Handling {RequestName}")]
    public static partial void HandlingRequest(
        this ILogger logger, string requestName);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Slow request {RequestName} completed in {ElapsedMs}ms")]
    public static partial void SlowRequest(
        this ILogger logger, string requestName, double elapsedMs);
}
```

## Current behaviour

`Behaviors/LoggingBehavior.cs` handles request/response logging today.
As logging requirements grow (per-feature log scopes, correlation ID injection,
audit-specific log levels), move the excess into dedicated classes here.

## What does NOT belong here

- Serilog configuration → Infrastructure / API `Program.cs`
- OpenTelemetry setup → Infrastructure
- Audit trail records → `Features/{Entity}/EventHandlers/` + Domain `AuditLog`
- MediatR request/response logging → `Behaviors/LoggingBehavior.cs`
