# Rate Limiting

ASP.NET Core's built-in `Microsoft.AspNetCore.RateLimiting` middleware is used.
No Redis, no custom middleware — only the in-process, policy-based limiter
provided by the framework.

---

## Algorithm Comparison

### Fixed Window

A counter is reset at the start of each fixed-length window (e.g. every 60 s).
All requests within that window are counted; once the limit is reached, requests
are rejected until the window resets.

```
requests
 |
 |  ████ ████ ████
 |  allowed  allowed  rejected
 +----+----+----+--> time
      0   30   60
      ^ reset  ^ reset
```

**Pros:** Simple, predictable, easy to reason about.  
**Cons:** Allows a double-burst at the window boundary — a client can send
`PermitLimit` requests just before the window resets and immediately
`PermitLimit` more just after.

**Used for:** `default`, `write`, `authentication`, `internal` policies.

---

### Sliding Window

The window slides continuously.  It is divided into `N` segments; each segment
tracks a fraction of the total limit.  As time advances, the oldest segment
is dropped and a new empty segment is added.

```
requests
 |
 |  ██ ██ ██ ██ ██ ██ ██
 |  (distributed evenly over time)
 +----+----+----+--> time
      0   30   60
```

**Pros:** Eliminates the boundary-burst problem; provides a smoother, more
uniform rate of acceptance.  
**Cons:** Slightly more memory usage per client (one counter per segment).

**Used for:** `read-only`, `search` policies.

---

### Token Bucket

A bucket is filled with tokens at a fixed replenishment rate.  Each request
consumes one token.  When the bucket is empty, requests are rejected.

```
tokens
 |
 | ████████████████
 |       \   burst
 |        ───────
 |  drain rate = replenishment rate
 +----+----+----+--> time
```

**Pros:** Allows controlled bursts (the bucket fills up while the API is idle),
making it ideal for APIs consumed by interactive users with unpredictable usage
patterns.  
**Cons:** More parameters to tune (token capacity, replenishment rate,
replenishment period).

**Not used currently** — Token Bucket is recommended for write operations in a
future iteration when client-SDK batching is implemented, or for a dedicated
"burst" allowance tier.

---

## Why These Algorithms Were Chosen

| Policy           | Algorithm       | Rationale                                                                      |
|------------------|-----------------|--------------------------------------------------------------------------------|
| `default`        | Fixed Window    | Simple catch-all; predictable for unknown callers.                             |
| `read-only`      | Sliding Window  | GET requests can be bursty from polling clients; smooth window prevents double-bursts at reset. |
| `write`          | Fixed Window    | Mutations trigger cache invalidation and audit writes; a hard limit per window is easier to reason about for capacity planning. |
| `search`         | Sliding Window  | Search queries are CPU-intensive; smooth distribution protects the database under sustained load. |
| `authentication` | Fixed Window    | Hard reset deters credential-stuffing attacks; no queuing means excess attempts receive an immediate 429. |
| `internal`       | Fixed Window    | Kubernetes liveness/readiness probes are periodic and well-behaved; a generous fixed window is sufficient. |

---

## Policy Defaults

All values are configurable in `appsettings.json` under the `RateLimiting` key.

| Policy           | Limit       | Window   | Queue | Algorithm       |
|------------------|-------------|----------|-------|-----------------|
| `default`        | 60 req/min  | 60 s     | 2     | Fixed Window    |
| `read-only`      | 100 req/min | 60 s × 4 seg | 5 | Sliding Window  |
| `write`          | 30 req/min  | 60 s     | 2     | Fixed Window    |
| `search`         | 20 req/30 s | 30 s × 3 seg | 2 | Sliding Window  |
| `authentication` | 10 req      | 15 min   | 0     | Fixed Window    |
| `internal`       | 300 req/min | 60 s     | 0     | Fixed Window    |

Queued requests are held until capacity is available.  A `QueueLimit` of 0
means excess requests are rejected immediately (no queuing).

---

## Endpoint → Policy Mapping

| Controller       | HTTP Method | Policy           |
|------------------|-------------|------------------|
| Products         | GET         | `read-only`      |
| Products         | GET /search | `search`         |
| Products         | POST        | `write`          |
| Products         | PUT         | `write`          |
| Products         | DELETE      | `write`          |
| Suppliers        | GET         | `read-only`      |
| Suppliers        | GET /search | `search`         |
| Suppliers        | POST        | `write`          |
| Suppliers        | PUT         | `write`          |
| Suppliers        | DELETE      | `write`          |
| Categories       | GET         | `read-only`      |
| Categories       | GET /search | `search`         |
| Categories       | POST        | `write`          |
| Categories       | PUT         | `write`          |
| Categories       | DELETE      | `write`          |
| Inventory        | POST *      | `write`          |
| Inventory        | GET *       | `read-only`      |
| Dashboard        | GET *       | `read-only`      |
| Reports          | GET *       | `read-only`      |
| `/health`        | GET         | `internal`       |
| `/health/live`   | GET         | `internal`       |
| `/health/ready`  | GET         | `internal`       |

---

## Client Identification

Requests are partitioned by client IP address:

1. **`X-Forwarded-For` header** — first entry in the comma-separated list.
   Used when the API is behind a reverse proxy (nginx, YARP, Kubernetes Ingress).
2. **`HttpConnection.RemoteIpAddress`** — TCP-level source IP (direct connections).
3. **`"unknown"`** — fallback when neither is available (e.g. test environments).

> **Security note:** `X-Forwarded-For` can be spoofed on the public internet
> if the reverse proxy does not strip/rewrite it. Ensure your ingress controller
> is configured to overwrite this header with the verified client IP.

---

## 429 Response Format

All rejections return an RFC 7807 ProblemDetails response.

```http
HTTP/1.1 429 Too Many Requests
Content-Type: application/problem+json
Retry-After: 42
X-Correlation-ID: a1b2c3d4e5f6...

{
  "status": 429,
  "title": "Too Many Requests",
  "type": "https://httpstatuses.io/429",
  "detail": "Rate limit exceeded. Please retry after the indicated period.",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"
}
```

The `Retry-After` header contains the number of seconds the client should wait
before retrying.  It is set when the rate limiter can calculate the reset time
(Fixed Window and Token Bucket policies); it may be absent for Sliding Window
rejections.

---

## Logging

Rejected requests are logged at `Warning` level via
`InventoryManagement.API.RateLimiting` category:

```
[14:32:01 WRN] InventoryManagement.API.RateLimiting
  Rate limit exceeded: POST /api/v1/products from client 192.168.1.42
```

Logged fields: `Method`, `Path`, `ClientKey`.  
Sensitive data (auth tokens, request bodies, user IDs) is **never** logged.

---

## Testing

Rate limiting is **disabled** in the `Testing` environment via
`appsettings.Testing.json`:

```json
"RateLimiting": {
  "Enabled": false
}
```

When `Enabled: false`, every named policy is replaced with a no-op
`RateLimitPartition.GetNoLimiter` so that `[EnableRateLimiting]` attributes on
controllers still resolve without error, but no request is ever rejected.

---

## Configuration Reference

```jsonc
// appsettings.json
"RateLimiting": {
  // Set to false to disable all rate limiting (e.g. Testing environment).
  "Enabled": true,

  // Fixed Window — applied to catch-all and write/auth/internal endpoints.
  // PermitLimit:   max requests per window
  // WindowSeconds: window duration
  // QueueLimit:    requests held pending capacity (0 = reject immediately)
  // SegmentsPerWindow: used by Sliding Window policies (ignored by Fixed Window)
  "Default":   { "PermitLimit": 60,  "WindowSeconds": 60,  "QueueLimit": 2 },
  "Write":     { "PermitLimit": 30,  "WindowSeconds": 60,  "QueueLimit": 2 },
  "Authentication": { "PermitLimit": 10, "WindowSeconds": 900, "QueueLimit": 0 },
  "Internal":  { "PermitLimit": 300, "WindowSeconds": 60,  "QueueLimit": 0 },

  // Sliding Window — applied to read-only and search endpoints.
  "ReadOnly":  { "PermitLimit": 100, "WindowSeconds": 60,  "QueueLimit": 5, "SegmentsPerWindow": 4 },
  "Search":    { "PermitLimit": 20,  "WindowSeconds": 30,  "QueueLimit": 2, "SegmentsPerWindow": 3 }
}
```

---

## Distributed Rate Limiting in Kubernetes — Recommendations

The current implementation is **in-process** (per-replica). In a multi-replica
Kubernetes deployment, each pod maintains independent counters, so a client
can effectively multiply its limit by the number of replicas (e.g. 3 replicas
× 100 req/min = 300 effective req/min).

### Recommended approaches (not implemented)

#### 1. Redis-backed distributed limiter

Replace `RateLimitPartition.GetFixedWindowLimiter` / `GetSlidingWindowLimiter`
with a custom `IRateLimiterPolicy<T>` backed by Redis atomic operations
(`INCR` + `EXPIRE`, or Lua scripts for sliding windows).

**Packages to consider:**
- [`RedisRateLimiting`](https://github.com/cristipufu/aspnetcore-redis-rate-limiting)
  (community) — drop-in replacement for the built-in `AddPolicy` calls.

```csharp
// Example (not implemented)
options.AddRedisFixedWindowLimiter(RateLimitPolicies.Write, redisOpts =>
{
    redisOpts.ConnectionMultiplexerFactory = () => redis;
    redisOpts.PermitLimit  = 30;
    redisOpts.Window       = TimeSpan.FromSeconds(60);
    redisOpts.QueueLimit   = 2;
});
```

#### 2. Ingress-level rate limiting

Offload rate limiting entirely to the Kubernetes Ingress controller:

- **nginx-ingress**: `nginx.ingress.kubernetes.io/limit-rps` annotation
- **Traefik**: `RateLimit` middleware
- **Istio**: `EnvoyFilter` with `local_rate_limit` or `ratelimit` service

This approach is entirely transparent to the application and works across
replicas without any code changes.

#### 3. API Gateway

Route all traffic through an API Gateway (AWS API Gateway, Azure API Management,
Kong, APISIX) that performs rate limiting at the edge before requests reach the
Kubernetes cluster.

### Upgrade path

1. Keep the current in-process implementation for single-replica or
   low-traffic deployments.
2. When horizontal scaling is needed:
   - Deploy Redis (already present in this application for caching).
   - Replace `RateLimitPartition.GetFixedWindowLimiter` calls in
     `RateLimitingExtensions.cs` with the Redis-backed equivalent.
   - No changes to controllers, policy names, or configuration keys are
     required — the `RateLimitPolicies` constants and `RateLimitSettings`
     POCO are algorithm-agnostic.
