# Caching Architecture

## Overview

This document describes the distributed caching layer built on top of **Redis**
(via `StackExchange.Redis`) and wired into the **MediatR pipeline** using a
generic `CachingBehavior`. The architecture is designed to be:

- **Technology-agnostic** at the Application layer — queries and handlers depend
  only on `ICacheService`, never on Redis directly.
- **Zero-touch for handlers** — cache reads happen transparently through the
  pipeline; read handlers require no caching code.
- **Explicitly opt-in** — only queries that implement `ICacheableQuery<T>` are
  cached. All commands and non-participating queries are unaffected.
- **Fail-safe** — any Redis failure is absorbed and logged as a warning; the
  application always falls through to the database.

---

## Layer Responsibilities

```
┌──────────────────────────────────────────────────────────┐
│  Application layer                                       │
│  ┌────────────────┐  ┌───────────────┐  ┌────────────┐  │
│  │ ICacheable     │  │ ICacheService │  │ CacheKeys/ │  │
│  │ ICacheableQuery│  │  (interface)  │  │ CacheOptions│ │
│  │ CachingBehavior│  └───────────────┘  └────────────┘  │
│  └────────────────┘                                      │
└──────────────────────────────────────────────────────────┘
                           │ injected
┌──────────────────────────▼───────────────────────────────┐
│  Infrastructure layer                                    │
│  ┌───────────────────────────────────────────────────┐   │
│  │  RedisCacheService  (implements ICacheService)    │   │
│  │  RedisSettings  (connection configuration)        │   │
│  └───────────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────────────┘
```

---

## MediatR Pipeline

```
Request
  └─► UnhandledExceptionBehavior
        └─► LoggingBehavior
              └─► PerformanceBehavior
                    └─► AuthorizationBehavior
                          └─► ValidationBehavior
                                └─► CachingBehavior   ← only for ICacheableQuery
                                      └─► Handler
```

`CachingBehavior` is registered **last** (immediately before the handler) so
that validation rejects invalid requests before any cache interaction occurs.

---

## Cache Hit / Miss Flow

```
CachingBehavior.Handle(request)
│
├─ request is not ICacheable?  ──────────────────────► next()  [pass-through]
│
├─ SkipCache = true?  ──────────────────────────────► handler → SET → return
│   (forced refresh: executes handler, writes result)
│
├─ GetAsync<TInner>(key)  ──── hit ─────────────────► BuildResult(hit)  [HIT]
│
└─ null  ───────────────────────────────────────────► handler  [MISS]
                                                       │
                        Result.IsSuccess = true ───────┤── SetAsync(key, value, ttl)
                        Result.IsFailure ───────────────┘── (not cached — errors never stored)
                                                       │
                                                       └── return response
```

### Why `Result<T>` is not cached directly

`Result<T>` has a private constructor that `System.Text.Json` cannot use for
deserialization. Only the **inner value** (`TInner`) is serialised to Redis as
UTF-8 JSON. On a cache hit, `Result.Success((dynamic)value)` reconstructs the
wrapper. The `MethodInfo` objects for `GetAsync<TInner>` and `SetAsync<TInner>`
are cached in static fields (computed once per JIT-compiled generic type
instantiation) — zero allocation per request.

---

## Cache Key Conventions

All cache keys are defined in `Application/CacheKeys/` as static factory
methods. **No string literals are permitted in query records or handlers.**

| Class | Method | Example key |
|---|---|---|
| `ProductCacheKeys` | `ById(id)` | `Product:3fa85f64-...` |
| `ProductCacheKeys` | `Paged(p, s)` | `Products:page:1:20` |
| `ProductCacheKeys` | `ListPrefix` | `Products:` _(prefix only)_ |
| `DashboardCacheKeys` | `Summary()` | `Dashboard:Summary` |
| `DashboardCacheKeys` | `LowStockPaged(p, s)` | `Dashboard:LowStock:page:1:20` |
| `DashboardCacheKeys` | `LowStockPrefix` | `Dashboard:LowStock:` _(prefix only)_ |
| `CategoryCacheKeys` | `ById(id)` | `Category:...` _(reserved)_ |
| `SupplierCacheKeys` | `ById(id)` | `Supplier:...` _(reserved)_ |
| `InventoryCacheKeys` | `Paged(p, s)` | `Inventory:transactions:page:1:20` _(reserved)_ |

### Naming pattern

```
"{Entity}:{id}"              — single-entity keys (singular, short TTL)
"{Entities}:page:{p}:{s}"   — paged list keys     (plural, grouped for bulk DEL)
"{Domain}:{Feature}:..."    — cross-entity keys    (e.g. Dashboard:Summary)
```

The **plural prefix** (e.g. `Products:`) is used with `RemoveByPrefixAsync` for
bulk invalidation of all paged variants in one SCAN+DEL operation. Individual
entity keys (singular, e.g. `Product:{id}`) are deleted precisely with
`RemoveAsync`.

The Redis `InstanceName` prefix (`InventoryManagement:`) is prepended by
`IDistributedCache` transparently — application code never includes it in keys.

---

## TTL Strategy

TTLs are defined in `appsettings.json` under `"Cache"` and bound to
`CacheOptions` via the Options Pattern. Query records declare a
`CacheExpirationPolicy` enum value; `CachingBehavior` resolves the concrete
`TimeSpan` at runtime.

```json
"Cache": {
  "DefaultExpiration":    "01:00:00",
  "DashboardExpiration":  "00:05:00",
  "MasterDataExpiration": "01:00:00",
  "ProductExpiration":    "00:10:00",
  "InventoryExpiration":  "00:05:00"
}
```

| Policy | Default TTL | Rationale |
|---|---|---|
| `Default` | 60 min | Safe fallback for uncategorised queries. |
| `Dashboard` | 5 min | Near-real-time widgets; stale data is quickly visible. |
| `MasterData` | 60 min | Categories and suppliers change rarely. |
| `Product` | 10 min | Invalidated eagerly on every mutation; TTL is a safety net. |
| `Inventory` | 5 min | Transaction data changes frequently. |

**Eager invalidation takes priority over TTL expiry.** A product update
immediately removes the relevant keys; the TTL only catches cases where
invalidation was missed (e.g. direct database edits).

---

## Cache Invalidation Strategy

### Product mutations

All three command handlers (Create, Update, Delete) call helper methods on
`ProductCacheKeys` after a successful `SaveChangesAsync`. No invalidation
logic is duplicated:

| Command | Invalidation call | Keys removed |
|---|---|---|
| Create | `ProductCacheKeys.InvalidateListsAsync(cache, ct)` | All `Products:page:*` |
| Update | `ProductCacheKeys.InvalidateProductAsync(cache, id, ct)` | `Product:{id}` + all `Products:page:*` |
| Delete | `ProductCacheKeys.InvalidateProductAsync(cache, id, ct)` | `Product:{id}` + all `Products:page:*` |

Create does not remove the individual product key because the new product has
no cached entry yet. Update and Delete must remove both the individual entry
(stale data) and all list pages (the product's position and count have changed).

### Dashboard

`DashboardCacheKeys.InvalidateAllAsync` is available for use when inventory
or product mutations require dashboard cache invalidation. It is not wired
automatically — see Future Recommendations.

---

## Configuration Reference

### `appsettings.json — "Cache"` section

| Key | Type | Default | Description |
|---|---|---|---|
| `DefaultExpiration` | `TimeSpan` | `01:00:00` | Fallback TTL. |
| `DashboardExpiration` | `TimeSpan` | `00:05:00` | Dashboard widgets. |
| `MasterDataExpiration` | `TimeSpan` | `01:00:00` | Categories, suppliers. |
| `ProductExpiration` | `TimeSpan` | `00:10:00` | Product queries. |
| `InventoryExpiration` | `TimeSpan` | `00:05:00` | Inventory transactions. |

### `appsettings.json — "Redis"` section

| Key | Type | Default | Description |
|---|---|---|---|
| `ConnectionString` | `string` | `localhost:6379` | StackExchange.Redis connection string. |
| `InstanceName` | `string` | `InventoryManagement:` | Key prefix for namespace isolation. |
| `DefaultAbsoluteExpirationMinutes` | `int` | `60` | Fallback TTL inside `RedisCacheService`. |
| `DefaultSlidingExpirationMinutes` | `int` | `20` | Sliding TTL (0 = disabled). |
| `ConnectRetry` | `int` | `3` | Connection retry attempts. |
| `ConnectTimeout` | `int` | `5000` | Connection timeout (ms). |
| `SyncTimeout` | `int` | `1000` | Command timeout (ms). |
| `Ssl` | `bool` | `false` | Require TLS (must be `true` in cloud deployments). |

---

## Serialization

Values are stored as **UTF-8 JSON bytes** using `System.Text.Json` with:

- `PropertyNamingPolicy = CamelCase` — matches ASP.NET Core's default serializer
  and keeps Redis CLI output human-readable.
- `PropertyNameCaseInsensitive = true` — tolerates minor key-casing drift on
  deserialization.
- `WriteIndented = false` — minimises entry size.

`Result<T>` is not serialized; only the inner `T` value is stored. This avoids
the private-constructor limitation and keeps cache entries agnostic to the
Result wrapper.

---

## Integration Test Isolation

Integration tests register `NullCacheService` in `RealPipelineWebApplicationFactory`,
which always returns a cache miss and silently no-ops all writes. This prevents:

- Cross-test cache pollution from a shared Redis instance.
- Test order dependency (tests that seed different data for the same cache key).

---

## Performance Review

| Concern | Current state | Recommendation |
|---|---|---|
| **Serialization** | UTF-8 JSON, camelCase | Acceptable. Consider MessagePack for high-throughput scenarios (smaller payload, faster serialize). |
| **Memory usage** | TTL-bounded entries; no in-memory L1 cache | Add `IMemoryCache` as an L1 layer for hot queries (e.g. product-by-id) to eliminate Redis network round-trips entirely. |
| **Cache key consistency** | Centralised in `CacheKeys/` | Correct. No string literals remain in application code. |
| **TTL strategy** | Policy-based, configurable per environment | Good. `ProductExpiration` is backed by eager invalidation so TTL acts as a safety net. |
| **Network calls** | One Redis round-trip per cache check | `ExistsAsync` uses Redis `EXISTS` (O(1), no data transfer). `RemoveByPrefixAsync` uses SCAN+DEL — call only during writes, never on read paths. |
| **Reflection overhead** | `MethodInfo` cached in static fields (once per type) | Negligible. For allocation-free dispatch consider `Func<>` delegates compiled from the `MethodInfo`. |

---

## Future Recommendations

### 1. L1 In-Memory Cache (Hot Path Optimization)
Layer `IMemoryCache` in front of Redis for the most-read keys (e.g.
`Product:{id}`, `Categories:list`). A two-level cache eliminates Redis network
latency for repeated reads within the same process lifetime.

### 2. Redis Pub/Sub for Distributed Invalidation
When running multiple API instances, invalidation via `RemoveAsync` only clears
the key on the Redis server — other instances' local L1 caches remain stale.
A Redis Pub/Sub channel (e.g. `cache:invalidation`) allows each instance to
subscribe and evict its L1 entries in response to write events from any instance.

### 3. Cache Warming
Pre-populate high-traffic keys (e.g. product list page 1, dashboard summary)
at application startup or after a deployment using a hosted `IHostedService`.
Prevents a cold-start stampede where all instances simultaneously miss the
cache and hit the database.

### 4. Dashboard Cache Invalidation from Product / Inventory Mutations
Currently `DashboardCacheKeys.InvalidateAllAsync` is available but not called
from product or inventory command handlers. Wiring it in would keep dashboard
widgets fresh immediately after stock changes. Implement via domain events or
explicit calls in the relevant handlers.

### 5. Distributed Locks (Cache Stampede Prevention)
When a popular key expires, many concurrent requests may simultaneously miss
the cache and execute the expensive database query. A short-lived distributed
lock (e.g. RedLock) on the cache key ensures only one request re-populates the
entry while others wait or serve a slightly stale value.

### 6. Sliding vs. Absolute Expiration per Query
`RedisCacheService` supports both `AbsoluteExpiration` and `SlidingExpiration`.
Currently only absolute TTLs are used. Frequently-accessed, slow-to-change
entries (e.g. category lists) benefit from sliding TTL to stay live while being
read regularly.

### 7. Cache Key Versioning
Prefix all keys with an application version or deployment timestamp
(e.g. `v2:Product:{id}`). On deployment, increment the version prefix and
all keys immediately become misses, effectively flushing the entire cache
without requiring `FLUSHDB`.
