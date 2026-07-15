# Dashboard Module

Read-only CQRS module that aggregates inventory data into five purpose-built widgets for an operations dashboard.

---

## Architecture

All queries follow the standard Application-layer pipeline:

```
Controller (ISender)
  → MediatR Pipeline (Logging → Performance → Authorization → Validation → Handler)
  → IApplicationDbContext (EF Core / Npgsql)
  → Result<T> → IActionResult
```

No commands exist in this module — all endpoints are idempotent `GET` requests.

---

## Widgets

### 1. Dashboard Summary (`GetSummaryQuery`)

Provides five headline KPIs for the top-of-page summary strip.

| Field | Source |
|---|---|
| `TotalProducts` | `COUNT(*)` on non-deleted Products |
| `TotalCategories` | `COUNT(*)` on non-deleted Categories |
| `TotalSuppliers` | `COUNT(*)` on non-deleted Suppliers |
| `CurrentInventoryQuantity` | `SUM(CurrentStock)` across all Products |
| `LowStockCount` | `COUNT(*)` where `CurrentStock <= LowStockThreshold` |

No validator is registered; the query carries no parameters, so the MediatR pipeline forwards it directly to the handler.

---

### 2. Low Stock Products (`GetLowStockProductsQuery`)

Paginated list of products at or below their reorder threshold.

- **Filter:** `CurrentStock <= LowStockThreshold`
- **Sort:** `CurrentStock ASC, Name ASC` (most critical first)
- **Projection:** AutoMapper `ProjectTo<GetLowStockProductsResponse>()` via `DashboardProfile`
- **Computed field:** `StockDeficit = LowStockThreshold − CurrentStock`
- **Pagination:** page 1–∞, page size 1–100

---

### 3. Recent Inventory Transactions (`GetRecentTransactionsQuery`)

Paginated activity feed of the most recent stock movements, with the name of the user who recorded each transaction.

- **Sort:** `TransactionDate DESC` (newest first)
- **User join:** LEFT JOIN with `AspNetUsers` using `CreatedBy` → projects `FirstName + " " + LastName` as `CreatedByName`  
  _(Note: `ApplicationUser.FullName` is a C# computed property; raw SQL concatenation is required for EF Core translation)_
- **Enum serialisation:** `TransactionType` is kept as CLR enum during the SQL projection and converted to string after `ToListAsync()` to avoid translation issues.
- **Pagination:** page 1–∞, page size 1–100

---

### 4. Inventory Movement (`GetInventoryMovementQuery`)

Time-series aggregation of StockIn vs. StockOut suitable for bar or line charts.

| Period | Label format | Grouping key |
|---|---|---|
| `Daily` | `yyyy-MM-dd` | Date portion of `TransactionDate` |
| `Weekly` | `yyyy-W{ww}` | `ISOWeek.GetWeekOfYear()` |
| `Monthly` | `yyyy-MM` | Year + month |

**Strategy:** date-range filtering happens at the database level (SQL `WHERE`). Grouping and label formatting run in memory after a minimal `{TransactionDate, Type, Quantity}` projection, avoiding complex EF Core translation for calendar logic.

**Validation:**
- `Period` must be `"Daily"`, `"Weekly"`, or `"Monthly"` (case-insensitive). An absent `period` query parameter defaults to `"Monthly"`.
- `DateFrom` must be ≤ `DateTo` when both are supplied.

---

### 5. Top Moving Products (`GetTopMovingProductsQuery`)

Ranks products by total volume of inventory movements (`TotalMovement = TotalStockIn + TotalStockOut`).

- **GroupBy:** `ProductId`, `ProductName`, `ProductSku` at the database level
- **Aggregations per group:** `TotalStockIn`, `TotalStockOut`, `TotalMovement`, `TransactionCount`
- **Sort:** `TotalMovement DESC`
- **Limit:** `TopN` (1–50, default 10)
- **Date filter:** optional `DateFrom` / `DateTo` applied as SQL `WHERE` predicates

---

## API Endpoints

All endpoints are under `GET /api/v1/dashboard/`.

| Endpoint | Query Parameters |
|---|---|
| `summary` | _(none)_ |
| `low-stock` | `pageNumber`, `pageSize` |
| `recent-transactions` | `pageNumber`, `pageSize` |
| `inventory-movement` | `period` (default `Monthly`), `dateFrom?`, `dateTo?` |
| `top-moving-products` | `topN` (default `10`), `dateFrom?`, `dateTo?` |

All paginated responses use `PagedResult<T>` with fields: `Items`, `TotalCount`, `Page`, `PageSize`, `TotalPages`, `HasPreviousPage`, `HasNextPage`.

Validation failures return `422 Unprocessable Entity` with a structured `ProblemDetails` body.

---

## Query Optimisation

- **`AsNoTracking()`** on all read queries — no change tracking overhead.
- **`ProjectTo<T>()`** (AutoMapper) for Low Stock Products — projects only required columns directly in SQL.
- **Minimal projection** for Inventory Movement — only `{TransactionDate, Type, Quantity}` are transferred from the database; grouping runs in C#.
- **SQL-level `GroupBy`** for Top Moving Products — aggregations computed by the database engine.
- **Global soft-delete filters** (`HasQueryFilter(e => !e.IsDeleted)`) are automatically applied to all queries; no manual `Where(!IsDeleted)` is needed.

---

## Future Redis Caching Strategy

> **Note:** Caching is **not implemented**. This section documents the recommended approach for a future performance layer.

| Query | Recommended TTL | Invalidation trigger |
|---|---|---|
| `GetSummary` | 30–60 s | Product/Category/Supplier create or delete; any stock change (StockIn, StockOut, StockAdjustment) |
| `GetLowStockProducts` | 30–60 s | StockIn, StockOut, StockAdjustment events |
| `GetInventoryMovement` | 5 min | Any inventory transaction |
| `GetTopMovingProducts` | 5–10 min | Any inventory transaction |
| `GetRecentTransactions` | ❌ Not recommended | Real-time activity feed — staleness is undesirable |

Cache keys should incorporate all query parameters (page, topN, period, date range) to avoid serving stale results for different filter combinations. Cache-aside pattern via a `ICacheService` decorator on the relevant `IQueryHandler` implementations is the preferred approach.
