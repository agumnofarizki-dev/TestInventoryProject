# Performance Review — Inventory Management API

> Reviewed: July 2026  
> Solution: `InventoryManagement.slnx` (.NET 8, PostgreSQL, Redis, OpenTelemetry)

---

## Table of Contents

1. [Overall Assessment](#1-overall-assessment)
2. [Performance Targets](#2-performance-targets)
3. [Review by Area](#3-review-by-area)
   - [3.1 EF Core](#31-ef-core)
   - [3.2 PostgreSQL Indexes](#32-postgresql-indexes)
   - [3.3 Redis Caching](#33-redis-caching)
   - [3.4 OpenTelemetry](#34-opentelemetry)
   - [3.5 Memory & Async](#35-memory--async)
   - [3.6 API Layer](#36-api-layer)
   - [3.7 Background Jobs](#37-background-jobs)
4. [Top 10 Optimization Opportunities](#4-top-10-optimization-opportunities)
5. [Expected High-Traffic Bottlenecks](#5-expected-high-traffic-bottlenecks)
6. [Recommended Order of Optimization](#6-recommended-order-of-optimization)
7. [k6 Load Testing Guide](#7-k6-load-testing-guide)
8. [Suggested Benchmark Scenarios](#8-suggested-benchmark-scenarios)

---

## 1. Overall Assessment

The codebase demonstrates solid engineering discipline: `AsNoTracking()` is applied consistently on all read paths, `ProjectTo<T>()` pushes column selection into SQL for paginated lists, all queries are async with `CancellationToken` threading, and a MediatR `CachingBehavior` pipeline stage is already wired. The indexing strategy for `products` and `inventory_transactions` is well-thought-out with composite and partial indexes.

**However, five areas carry meaningful production risk under load:**

| Risk | Severity |
|---|---|
| `GetInventoryMovement` loads ALL transactions into memory | HIGH |
| StockIn / StockOut / Adjustment do NOT invalidate Dashboard or Product caches | HIGH |
| `SearchProducts` and `SearchSuppliers` lack GIN trigram indexes on all search columns | MEDIUM |
| `GetSummary` fires 5 sequential DB round-trips on every cache miss | MEDIUM |
| 100% OTel trace sampling will be expensive in high-traffic production | MEDIUM |

---

## 2. Performance Targets

### GET endpoints

| Percentile | Target |
|---|---|
| P50 | < 50 ms |
| P95 | < 200 ms |
| P99 | < 500 ms |

### POST / command endpoints (StockIn, StockOut, Create)

| Percentile | Target |
|---|---|
| P50 | < 150 ms |
| P95 | < 500 ms |
| P99 | < 1 000 ms |

### Error rates

| Metric | Target |
|---|---|
| HTTP 5xx rate | < 0.1 % |
| Total error rate (4xx + 5xx) | < 1 % |

### Cache effectiveness (when Redis is available)

| Metric | Target |
|---|---|
| Cache hit rate for GET /products | > 80 % |
| Cache hit rate for GET /dashboard/summary | > 90 % |

---

## 3. Review by Area

### 3.1 EF Core

#### ✅ What is good

| Finding | Detail |
|---|---|
| `AsNoTracking()` | Applied on every read-only handler. No tracked reads detected. |
| `ProjectTo<T>()` | Used on all paginated list queries (`GetProducts`, `SearchProducts`, `GetLowStockProducts`, `GetStockHistory`). Only required columns are transferred from the database. |
| No N+1 patterns | All handlers use either a single query or explicit JOIN projections. `GetSupplierReport` consciously issues two queries and joins in memory with O(1) dictionary lookup. |
| Include usage | `Include(p => p.Images)` is used only in `GetProductByIdHandler` where the images collection is actually needed in the response. |
| SplitQuery | Not needed — no queries have more than one collection Include. |
| Soft-delete filter | Global query filter on all soft-delete entities eliminates per-query `WHERE is_deleted = false` predicates. |

#### ⚠️ Issues found

**[EF-1] `GetSummaryHandler` fires 5 sequential database round-trips**

File: `Features/Dashboard/GetSummary/GetSummaryHandler.cs`

```csharp
// Current: 5 sequential awaits = 5 network round-trips
var totalProducts           = await _context.Products.AsNoTracking().CountAsync(ct);
var totalCategories         = await _context.Categories.AsNoTracking().CountAsync(ct);
var totalSuppliers          = await _context.Suppliers.AsNoTracking().CountAsync(ct);
var currentInventoryQuantity = await _context.Products.AsNoTracking().SumAsync(...);
var lowStockCount           = await _context.Products.AsNoTracking().CountAsync(...);
```

`GetSummaryQuery` is cached, so this only matters on a cache miss (startup, cache restart, or TTL expiry). At 5 × ~5 ms/round-trip, the miss cost is ~25 ms before handler logic, but the queries could run in parallel:

```csharp
// Recommended: Task.WhenAll to parallelise independent DB calls
var (c1, c2, c3, c4, c5) = await (
    _context.Products.AsNoTracking().CountAsync(ct),
    _context.Categories.AsNoTracking().CountAsync(ct),
    _context.Suppliers.AsNoTracking().CountAsync(ct),
    _context.Products.AsNoTracking().SumAsync(p => p.CurrentStock, ct),
    _context.Products.AsNoTracking().CountAsync(p => p.CurrentStock <= p.LowStockThreshold, ct)
).WhenAll(); // Note: requires a WhenAll helper for tuples, or use Task.WhenAll with array
```

**[EF-2] `GetInventoryMovementHandler` materialises all transactions into memory**

File: `Features/Dashboard/GetInventoryMovement/GetInventoryMovementHandler.cs`

```csharp
// Loads ALL transactions in the date range into memory
var transactions = await _context.InventoryTransactions
    .AsNoTracking()
    .Where(t => ...)
    .Select(t => new { t.TransactionDate, t.Type, t.Quantity })
    .ToListAsync(cancellationToken);
// Then groups in C#
```

With no `dateFrom`/`dateTo` parameters and millions of transactions, this will OOM the server. The in-memory grouping is justified for typical 30-day windows (~thousands of rows) but is dangerous when the date range is unbounded.

**Recommendation:** Push grouping into SQL using a raw SQL query or a database view, or enforce a maximum date range (e.g. 365 days).

**[EF-3] Same pattern in `GetInventoryMovementReportHandler`**

File: `Features/Reports/GetInventoryMovementReport/GetInventoryMovementReportHandler.cs`

Same materialise-then-group approach. For a full-history report with no date filter on a large dataset, this will be slow and memory-intensive. Enforce a maximum date range or add pagination.

---

### 3.2 PostgreSQL Indexes

#### ✅ What is good

**Products table:**
- `uix_products_sku_active` — partial unique index on `sku` (non-deleted)
- `uix_products_barcode_active` — partial unique index on `barcode` (non-null, non-deleted)
- `ix_products_category_id` — B-Tree for category filter
- `ix_products_supplier_id` — B-Tree for supplier filter
- `ix_products_status_deleted` — composite `(is_deleted, status)` for list queries
- `ix_products_low_stock` — partial index for low-stock dashboard
- **`ix_products_name_trgm`** — GIN trigram index on `name` for LIKE search ✅

**Inventory transactions table:**
- `ix_txn_product_date` — composite `(product_id, transaction_date DESC)` — covers `GetStockHistory`
- `ix_txn_transaction_date` — for date-range queries
- `ix_txn_type_date` — for dashboard movement chart
- `ix_txn_product_type_date` — for movement report per product per type
- `ix_txn_supplier_id` — traceability
- `ix_txn_created_by` — operator audit

#### ⚠️ Missing indexes

**[IDX-1] `SearchProducts` — LIKE on `sku` and `barcode` has no GIN trigram support**

The GIN trgm index `ix_products_name_trgm` only covers `name`. The search handler also applies `LIKE` on `sku.value` and `barcode.value`. Without trigram indexes, these fall back to a sequential scan.

```sql
-- Recommended migration additions:
CREATE INDEX ix_products_sku_trgm     ON products USING gin(sku gin_trgm_ops)     WHERE is_deleted = false;
CREATE INDEX ix_products_barcode_trgm ON products USING gin(barcode gin_trgm_ops) WHERE is_deleted = false AND barcode IS NOT NULL;
```

**[IDX-2] `SearchSuppliers` — no GIN trigram indexes on any search column**

`SearchSuppliersHandler` applies `LIKE` on `name`, `email`, `contact_person`, and `phone`. None of these have GIN trgm indexes, so all searches are full-table scans.

```sql
-- Recommended migration additions:
CREATE INDEX ix_suppliers_name_trgm            ON suppliers USING gin(name gin_trgm_ops)             WHERE is_deleted = false;
CREATE INDEX ix_suppliers_email_trgm           ON suppliers USING gin(email gin_trgm_ops)            WHERE is_deleted = false;
CREATE INDEX ix_suppliers_contact_person_trgm  ON suppliers USING gin(contact_person gin_trgm_ops)   WHERE is_deleted = false AND contact_person IS NOT NULL;
```

**[IDX-3] `SearchCategories` — LIKE on name has no GIN trigram index**

`CategoryConfiguration` only has a partial unique B-Tree index on `name`. `SearchCategoriesHandler` performs a `LIKE` search; with many categories this will be a full-table scan.

```sql
CREATE INDEX ix_categories_name_trgm ON categories USING gin(name gin_trgm_ops) WHERE is_deleted = false;
```

**[IDX-4] `GetProductReport` — LIKE search on `name` and `sku` (same issue)**

`GetProductReportHandler` uses `Contains()` for name/sku search without going through the trgm index path.

**[IDX-5] No index on `products.name` (B-Tree) for ORDER BY in list queries**

`GetProductsHandler` and `SearchProductsHandler` both `ORDER BY name`. The GIN index on `name` cannot service a B-Tree sort. Adding a B-Tree index improves sort performance for large datasets:

```sql
CREATE INDEX ix_products_name_btree ON products (name) WHERE is_deleted = false;
```

---

### 3.3 Redis Caching

#### ✅ What is good

- `CachingBehavior` pipeline behavior centralises cache get/set logic — no handler-level boilerplate.
- Strongly-typed cache key factories (`ProductCacheKeys`, `DashboardCacheKeys`, etc.) — no magic strings.
- TTLs are externalised in `CacheOptions` (configurable per environment).
- `RedisCacheService` absorbs all Redis exceptions and falls through to the database — no cascading failures on Redis downtime.
- Cache hit/miss counters are tracked via `AppMetrics.CacheHits` / `AppMetrics.CacheMisses`.

#### ⚠️ Issues found

**[CACHE-1] StockIn / StockOut / Adjustment do NOT invalidate caches**

Files: `StockInHandler.cs`, `StockOutHandler.cs`, `StockAdjustmentHandler.cs`

After a stock movement:
- `GetProductByIdQuery` cache for the affected product → stale `currentStock`
- `Dashboard:Summary` cache → stale `currentInventoryQuantity` and `lowStockCount`
- `Dashboard:LowStock:*` cache → stale low-stock list
- `Products:page:*` cache → stale `currentStock` and `isLowStock` in list items

None of these are invalidated. The Dashboard TTL (5 min) and Product TTL (10 min) act as the only freshness mechanism, meaning a user could see stale stock data for up to 10 minutes after a movement.

**Recommendation:** Inject `ICacheService` and `DashboardCacheKeys.InvalidateAllAsync()` + `ProductCacheKeys.InvalidateProductAsync()` into all three handlers.

**[CACHE-2] `SearchProductsQuery` is not cached**

`SearchProductsQuery` does not implement `ICacheableQuery<T>`. Every search hits the database. Given that `LIKE '%term%'` even with a GIN index is more expensive than a B-Tree scan, caching hot search terms would reduce DB load significantly.

**Cache key suggestion:** `Products:search:{keyword.ToLowerInvariant()}:{pageNumber}:{pageSize}`  
**Recommended TTL:** `CacheExpirationPolicy.Product` (10 min), invalidated on `Product.Create/Update/Delete`.

**[CACHE-3] `GetRecentTransactionsQuery`, `GetInventoryMovementQuery`, `GetTopMovingProductsQuery` are not cached**

These three dashboard endpoints hit the database on every request. They are good candidates for short-TTL caching (30–60 seconds for Recent Transactions; 1–5 minutes for the chart data).

**[CACHE-4] `CachingBehavior` uses `MethodInfo.Invoke` for generic dispatch**

The reflected method invocation creates boxing overhead and avoids JIT inlining. For high-throughput scenarios this is measurable. The fix is to use a generic interface dispatch via a wrapper class pattern, eliminating reflection entirely.

---

### 3.4 OpenTelemetry

#### ✅ What is good

- ASP.NET Core instrumentation with exception recording and HTTP semantic conventions.
- EF Core instrumentation: SQL statement text captured as `db.statement`.
- `SlowQueryInterceptor` tags the active span with `db.slow_query = true` — searchable in any backend.
- Custom `AppMetrics` counters and histograms for business events (StockIn, StockOut, cache hits).
- `MetricsBehavior` records P50/P95/P99 histograms per MediatR request name.
- `TelemetryBehavior` creates a child span per MediatR request with request name tag.
- OTLP export configured for any W3C-compliant collector.

#### ⚠️ Issues found

**[OTL-1] Redis instrumentation is not wired**

```csharp
// ObservabilityExtensions.cs — commented out:
// .AddRedisInstrumentation()
```

Cache GET/SET latencies are invisible in traces. A slow Redis call looks like a slow handler with no DB span.

**Recommendation:** Add `OpenTelemetry.Instrumentation.StackExchangeRedis` NuGet and uncomment `.AddRedisInstrumentation(multiplexer)`.

**[OTL-2] No trace sampling configured**

```csharp
// ── Future: Sampling ─────────────────────────────────────────────────────
// .SetSampler(new TraceIdRatioBasedSampler(settings.SamplingRatio))
```

100% sampling in production will send every request as a trace. At 100 req/s with 5 spans per request, this is 500 spans/sec to the collector. At 1 000 req/s, 5 000 spans/sec.

**Recommendation:** Add `SamplingRatio: 0.1` (10%) to `ObservabilitySettings` and activate `TraceIdRatioBasedSampler`. Always-sample errors with `ParentBasedSampler`.

**[OTL-3] No Prometheus exporter**

```csharp
// ── Future: Prometheus exporter ──────────────────────────────────────────
// .AddPrometheusExporter()
```

`AppMetrics` instruments are only exported via OTLP. A Prometheus `/metrics` endpoint enables Grafana alerting without an OTLP collector.

**[OTL-4] HttpClient instrumentation not wired**

Outbound HTTP calls (if any are added in future) will produce no spans. Keeping `.AddHttpClientInstrumentation()` in place avoids invisible latency when email or webhook clients are introduced.

**[OTL-5] Log records have no OTLP exporter**

The log provider is wired to the OTel pipeline for trace correlation, but no exporter is attached. Structured logs are not shipped to any log aggregator (Loki, Seq, Datadog Logs) via OTel.

---

### 3.5 Memory & Async

#### ✅ What is good

- All handlers are fully async with `CancellationToken` threading throughout.
- `ProjectTo<T>()` avoids materialising full entities for list queries.
- `static` lambdas in OTel enrichment callbacks — zero allocations per request.
- `AppMetrics` instruments are `static readonly` — single allocation at startup.
- `JsonSerializerOptions` in `RedisCacheService` is `static readonly` — single allocation.

#### ⚠️ Issues found

**[MEM-1] `GetInventoryMovementHandler` — unbounded memory allocation**

As described in EF-2, the handler loads all matching transactions into a `List<T>` in memory. With a year of daily transactions at 1 000 movements/day, a full-year query would materialise 365 000 objects. With monthly groups the response is 12 items — 99.9% of the data is discarded after aggregation.

**Fix:** Push the grouping and aggregation into SQL:

```sql
SELECT
    DATE_TRUNC('day', transaction_date)::date AS period_label,
    SUM(CASE WHEN transaction_type = 'StockIn'  THEN quantity ELSE 0 END) AS total_stock_in,
    SUM(CASE WHEN transaction_type = 'StockOut' THEN quantity ELSE 0 END) AS total_stock_out,
    COUNT(*) AS transaction_count
FROM inventory_transactions
WHERE transaction_date BETWEEN @from AND @to
GROUP BY 1
ORDER BY 1;
```

**[MEM-2] `CachingBehavior` — reflection allocations on every request**

`MethodInfo.Invoke` allocates a `Task` box and an `object[]` argument array on every cache GET/SET. For a query running 1 000 times/second, this contributes meaningfully to GC pressure.

**Fix:** Replace with a compiled delegate or a wrapper generic class.

**[MEM-3] `GetRecentTransactionsHandler` — `CountAsync` with no WHERE clause**

```csharp
var totalCount = await _context.InventoryTransactions
    .AsNoTracking()
    .CountAsync(cancellationToken); // counts ALL rows in the table
```

This `COUNT(*)` will take progressively longer as the `inventory_transactions` table grows. At 10 million rows, a `COUNT(*)` without an index hint takes 200–500 ms in PostgreSQL.

**Fix:** Use a page-window-only approach (return `hasMore` instead of `totalCount`) or cache the total count with a short TTL.

---

### 3.6 API Layer

#### ✅ What is good

- All list endpoints are paginated with configurable `pageNumber` / `pageSize`.
- Rate limiting applied per endpoint type (Read: 100 req/min, Write: 30 req/min, Search: 20/30 s).
- `ProjectTo<T>()` ensures minimal DTO projection.
- Response content negotiation is set to `application/json`.

#### ⚠️ Issues found

**[API-1] Report endpoints return unbounded lists**

```
GET /api/v1/reports/inventory-movement   → IReadOnlyList<T>  (no pagination)
GET /api/v1/reports/supplier-report      → IReadOnlyList<T>  (no pagination)
```

With a large date range and many products/suppliers, these responses can be megabytes in size. A client with a slow connection keeps a response buffer open for seconds.

**Recommendation:** Add pagination to both report endpoints, or add a `maxRecords` hard cap (e.g. 5 000).

**[API-2] No response compression**

`UseResponseCompression()` is not enabled. JSON responses with repeated field names (paginated lists, reports) compress 60–80% with gzip. For a 50 KB product list, this saves ~35 KB per response.

**Recommendation:** Add `builder.Services.AddResponseCompression()` and `app.UseResponseCompression()` in `Program.cs`.

**[API-3] `GetProductsHandler` double-count query for pagination**

The `COUNT` query and the `SELECT` query share the same `baseQuery` variable, meaning EF Core executes two separate SQL round-trips per paginated request. This is correct but means every paginated page costs 2 DB queries. Consider returning `hasNextPage` + `hasPreviousPage` booleans and skipping the COUNT on interior pages.

---

### 3.7 Background Jobs

#### ✅ What is good

- `BackgroundJobBase` handles the interval loop, cancellation, OTel span creation, exception isolation, and status tracking — all jobs inherit this automatically.
- `IServiceScopeFactory` usage is correct — a new scope is created per execution to prevent lifetime mismatch.
- `LowStockMonitoringBackgroundService` uses `AsNoTracking()` and projects to a minimal record.
- Job status is tracked by `BackgroundJobStatusTracker` and exposed by `BackgroundJobsHealthCheck`.

#### ⚠️ Issues found

**[JOB-1] `CacheCleanupBackgroundService` is a placeholder**

The `"Products:"` prefix cleanup is commented out. The job only clears `"Dashboard:"` entries. If Products list pages accumulate without cleanup, stale data can persist beyond the TTL.

**[JOB-2] `LowStockMonitoringBackgroundService` does not invalidate the Dashboard cache**

When the job detects low-stock items, it logs but does not call `DashboardCacheKeys.InvalidateAllAsync()`. The Dashboard summary cached value may show an outdated `lowStockCount` until the TTL expires.

**[JOB-3] No circuit breaker on database calls in background jobs**

If PostgreSQL is unavailable, both background jobs will log an error every interval (default: 5 minutes for LowStockMonitoring). A circuit-breaker pattern (or exponential backoff with jitter) would reduce log noise and connection pool pressure.

---

## 4. Top 10 Optimization Opportunities

| # | Opportunity | Expected Impact | Effort |
|---|---|---|---|
| 1 | **Cache invalidation in StockIn/StockOut/Adjustment handlers** | Eliminates stale Dashboard + Product data; no DB change needed | Low |
| 2 | **Push `GetInventoryMovement` grouping into SQL** | Eliminates memory spike; reduces handler latency from ~200 ms to ~20 ms for large ranges | Medium |
| 3 | **GIN trigram indexes on `sku`, `barcode`, supplier columns** | SearchProducts and SearchSuppliers become index seeks instead of seq scans | Low (migration only) |
| 4 | **Cache `SearchProductsQuery`** | Cuts DB load for repeated keyword searches; cache key is deterministic | Low |
| 5 | **Cache `GetRecentTransactionsQuery` and `GetTopMovingProductsQuery`** | Removes two uncached hot-path DB queries from every dashboard open | Low |
| 6 | **Response compression middleware** | 60–80 % bandwidth reduction on list/report responses | Very Low |
| 7 | **Parallelise `GetSummaryHandler` queries** | 5 sequential round-trips → 1 parallel batch; reduces miss latency by ~80 % | Low |
| 8 | **OTel trace sampling (10 %)** | Reduces collector ingestion cost by 90 %; unblocks using OTLP in production | Very Low (config only) |
| 9 | **Redis instrumentation** | Makes cache latency visible in traces | Very Low (one line) |
| 10 | **Add B-Tree index on `products.name`** | Speeds up `ORDER BY name` on paginated product lists at scale | Very Low (migration only) |

---

## 5. Expected High-Traffic Bottlenecks

### Dashboard endpoint (`GET /api/v1/dashboard/summary`)

**Load pattern:** Every authenticated user opens the dashboard on login.  
**Bottleneck:** On cache miss, 5 sequential DB queries run. After a Redis restart (or at startup), a thundering herd of requests all miss the cache simultaneously, each issuing 5 queries.  
**Fix:** Cache warming on startup + parallelise the 5 queries.

### Product search (`GET /api/v1/products/search`)

**Load pattern:** Search is the most frequent user interaction.  
**Bottleneck:** Every request hits the DB (`SearchProductsQuery` is not cached). The `LIKE '%term%'` on `sku` and `barcode` has no GIN index — these degrade to seq scans.  
**Fix:** Cache search results + add GIN trgm indexes on `sku` and `barcode`.

### Inventory movement dashboard chart (`GET /api/v1/dashboard/inventory-movement`)

**Load pattern:** Dashboard users who set the period to "all time" or a multi-year range.  
**Bottleneck:** Loads ALL transactions in the range into memory. An unbounded query with 1 M rows will materialise ~100 MB of objects and trigger a large GC.  
**Fix:** Push grouping into SQL. Add a hard limit on the date range.

### Stock writes under concurrent load

**Load pattern:** Multiple operators issuing StockIn/StockOut simultaneously on the same product.  
**Bottleneck:** EF Core optimistic concurrency (`xmin`) will throw `DbUpdateConcurrencyException` when two transactions try to update the same product row simultaneously. The handler does not retry.  
**Fix:** Add retry-with-backoff on `DbUpdateConcurrencyException` in StockIn/StockOut/Adjustment handlers.

### `inventory_transactions` COUNT(*) in `GetRecentTransactions`

**Load pattern:** Dashboard users paging through recent transactions.  
**Bottleneck:** `CountAsync()` with no WHERE clause scans the entire `inventory_transactions` table. Grows linearly with transaction volume.  
**Fix:** Cache the count or switch to cursor-based pagination.

---

## 6. Recommended Order of Optimization

### Phase 1 — No-Code-Risk wins (1–2 days)

1. Add GIN trigram indexes on `sku`, `barcode`, supplier `name`, `email`, `contact_person` via a new migration.
2. Add B-Tree index on `products.name` via migration.
3. Enable response compression (`AddResponseCompression`).
4. Enable OTel trace sampling (`SamplingRatio: 0.1` in config).
5. Wire Redis instrumentation (one line in `ObservabilityExtensions`).

### Phase 2 — Cache correctness (1 day)

6. Add `ICacheService` injection + invalidation calls to `StockInHandler`, `StockOutHandler`, `StockAdjustmentHandler`.
7. Add `SearchProductsQuery : ICacheableQuery<T>` with deterministic cache key.
8. Add `ICacheableQuery<T>` to `GetRecentTransactionsQuery` and `GetTopMovingProductsQuery` with short TTLs (30 s–1 min).

### Phase 3 — Query optimisation (2–3 days)

9. Parallelise `GetSummaryHandler` queries with `Task.WhenAll`.
10. Push `GetInventoryMovementHandler` grouping into SQL (raw SQL or stored function).
11. Add date-range maximum enforcement to `GetInventoryMovementReportHandler`.
12. Add retry logic for `DbUpdateConcurrencyException` in inventory command handlers.

### Phase 4 — Observability (1 day)

13. Enable Prometheus exporter (`AddPrometheusExporter`).
14. Add OTLP log exporter.
15. Configure `ParentBasedSampler` to always sample errors regardless of ratio.

---

## 7. k6 Load Testing Guide

### Prerequisites

```bash
# Install k6 (Windows)
winget install k6

# Install k6 (macOS)
brew install k6

# Install k6 (Docker)
docker pull grafana/k6
```

### Environment variables

| Variable | Default | Description |
|---|---|---|
| `BASE_URL` | `https://localhost:62076` | API base URL |
| `ADMIN_USERNAME` | `admin` | Login username |
| `ADMIN_PASSWORD` | `Admin123!` | Login password |
| `VUS` | `10` | Number of virtual users |
| `DURATION` | `1m` | Test duration |
| `PAGE_SIZE` | `20` | Pagination page size |

### Running scripts

```bash
# Smoke test — verify API is healthy after deployment
k6 run k6/smoke.js

# Login load test
k6 run -e VUS=20 -e DURATION=2m k6/login.js

# GET products (with cache warm-up)
k6 run -e VUS=30 -e DURATION=3m k6/get-products.js

# Search products (cold, no cache)
k6 run -e VUS=20 -e DURATION=2m k6/search-products.js

# Dashboard endpoints
k6 run -e VUS=40 -e DURATION=3m k6/dashboard.js

# Stock-in load test
k6 run -e VUS=15 -e DURATION=2m k6/stock-in.js

# Stock-out load test
k6 run -e VUS=10 -e DURATION=2m k6/stock-out.js

# Full mixed-workload scenario (all traffic types simultaneously)
k6 run -e VUS=20 -e DURATION=5m k6/full-scenario.js

# Against staging/production
k6 run \
  -e BASE_URL=https://api.example.com \
  -e ADMIN_USERNAME=loadtest \
  -e ADMIN_PASSWORD=SecurePassword123! \
  -e VUS=50 \
  -e DURATION=10m \
  k6/full-scenario.js
```

### Interpreting results

```
✓ http_req_duration{endpoint:get_products}............: avg=28ms  p(95)=87ms   p(99)=143ms
✓ http_req_duration{endpoint:search_products}.........: avg=145ms p(95)=198ms  p(99)=312ms
✗ http_req_duration{endpoint:inventory_movement}......: avg=890ms p(95)=2100ms p(99)=5300ms  ← OVER TARGET
✓ http_req_failed.....................................: 0.23%
```

- Lines marked `✓` passed their threshold.
- Lines marked `✗` failed their threshold and identify bottlenecks.
- `p(95)` is the primary SLO metric for each endpoint tag.

### Output formats

```bash
# JSON output for CI/CD integration
k6 run --out json=results.json k6/smoke.js

# InfluxDB + Grafana
k6 run --out influxdb=http://localhost:8086/k6 k6/full-scenario.js

# k6 Cloud
k6 cloud k6/full-scenario.js
```

---

## 8. Suggested Benchmark Scenarios

### Scenario A — Baseline (pre-optimization)

**Goal:** Establish current P95 baselines before any changes.

```bash
k6 run -e VUS=10 -e DURATION=2m k6/full-scenario.js > baseline.txt
```

Record P95 for: `get_products`, `search_products`, `dashboard_summary`, `stock_in`, `stock_out`.

### Scenario B — Cache effectiveness

**Goal:** Measure the impact of the Redis cache.

1. Run with Redis disabled (set `Redis:ConnectionString` to an unreachable host).
2. Run with Redis enabled and warm cache.
3. Compare P95 values — expect >50% reduction for cached endpoints.

```bash
# Cold (no Redis)
k6 run -e VUS=20 -e DURATION=2m k6/get-products.js > no-cache.txt

# Warm (Redis enabled, cache pre-warmed)
k6 run -e VUS=20 -e DURATION=2m k6/get-products.js > warm-cache.txt
```

### Scenario C — Search stress test

**Goal:** Validate GIN trigram index effectiveness.

```bash
# Before GIN index on sku/barcode:
k6 run -e VUS=20 -e DURATION=3m k6/search-products.js > search-before.txt

# After adding the migration:
k6 run -e VUS=20 -e DURATION=3m k6/search-products.js > search-after.txt
```

Expect P95 to drop from ~500 ms to ~50 ms for keyword searches that match `sku` or `barcode`.

### Scenario D — Concurrent stock writes (concurrency stress)

**Goal:** Find the concurrency ceiling for stock movements and measure `DbUpdateConcurrencyException` frequency.

```bash
k6 run -e VUS=30 -e DURATION=5m k6/stock-in.js
```

Monitor the API logs for `DbUpdateConcurrencyException` — these appear as 500 errors if no retry is implemented. Use this baseline to justify the retry-with-backoff implementation.

### Scenario E — Dashboard under load (thundering herd)

**Goal:** Simulate all users opening the dashboard simultaneously after a Redis restart.

1. Clear the Redis cache: `redis-cli FLUSHDB`
2. Immediately run:

```bash
k6 run -e VUS=50 -e DURATION=30s k6/dashboard.js
```

Watch for P99 spikes on `dashboard_summary` (cache miss → 5 sequential DB queries × 50 VUs = 250 concurrent queries). After ~5 s the cache warms and P95 should drop below 50 ms.

### Scenario F — Production-scale soak test (30 minutes)

**Goal:** Identify memory leaks, connection pool exhaustion, and GC pressure over sustained load.

```bash
k6 run \
  -e BASE_URL=https://staging.example.com \
  -e VUS=25 \
  -e DURATION=30m \
  k6/full-scenario.js
```

Monitor:
- .NET GC pause time (`dotnet-counters monitor`)
- PostgreSQL connection count (`pg_stat_activity`)
- Redis memory usage (`redis-cli INFO memory`)
- API process working set (Task Manager / `ps`)
