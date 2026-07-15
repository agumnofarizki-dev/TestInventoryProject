# Behaviors

MediatR `IPipelineBehavior<TRequest, TResponse>` implementations that wrap every
request passing through the mediator. Behaviours are cross-cutting concerns —
they execute for all requests without any handler knowing about them.

## Pipeline Order

Registered in `DependencyInjection.AddApplication()` in this order:

```
Incoming request
      │
      ▼
 LoggingBehavior          ← captures elapsed time, logs slow requests (> 500 ms)
      │
      ▼
 ValidationBehavior       ← runs all IValidator<TRequest> instances
      │
      ▼
 [future: CachingBehavior]
      │
      ▼
 Handler
      │
      ▼
 Response
```

## Current behaviours

| File | Responsibility |
|------|---------------|
| `LoggingBehavior.cs` | Structured request/response logging with elapsed time |
| `ValidationBehavior.cs` | Executes FluentValidation validators; throws `ValidationException` on failure |

## Planned behaviours

| Behaviour | Folder | Trigger |
|-----------|--------|---------|
| `CachingBehavior` | `Caching/` | Queries implementing `ICacheableQuery` |
| `TransactionBehavior` | here | Commands implementing `ITransactionalCommand` |
| `PerformanceBehavior` | `Logging/` | Requests exceeding a configurable threshold |

## What does NOT belong here

- Cache key logic → `Caching/`
- Logging utilities → `Logging/`
- Authorization checks → `Authorization/`
