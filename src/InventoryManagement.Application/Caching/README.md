# Caching

Cache key definitions, cache configuration constants, and the caching
pipeline behaviour. The Application layer defines **what** should be cached
and **what key** identifies it; Infrastructure implements **how** it is cached
(Redis via `IDistributedCache` or `IMemoryCache`).

## Planned contents

```
Caching/
├── CacheKeys.cs             ← static class: all Redis key patterns
├── CacheDurations.cs        ← static class: TTL constants
├── ICacheableQuery.cs       ← marker interface for cacheable queries
└── CachingBehavior.cs       ← MediatR pipeline behaviour
```

## Cache key patterns (planned)

```csharp
public static class CacheKeys
{
    public static string Categories()      => "inventory:categories:all";
    public static string Category(Guid id) => $"inventory:category:{id}";
    public static string Suppliers()       => "inventory:suppliers:all";
    public static string Product(Guid id)  => $"inventory:product:{id}";
    public static string Dashboard()       => "inventory:dashboard:summary";
}
```

## Cacheable query convention (planned)

```csharp
public interface ICacheableQuery
{
    string CacheKey { get; }
    TimeSpan CacheDuration { get; }
}

// CachingBehavior checks: if TRequest : ICacheableQuery → try cache first
```

## Invalidation

Cache invalidation is triggered by domain event handlers (in `Features/{Entity}/EventHandlers/`)
when a domain event signals a state change. Handlers call `ICacheService.RemoveAsync(key)`.

**Never cached:** authentication operations, audit log queries, individual
transaction records.

## What does NOT belong here

- Cache implementation (Redis client) → Infrastructure
- Event handlers that invalidate cache → `Features/`
- General response types → `Responses/`
