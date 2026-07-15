# Reports Module

Read-only CQRS module providing five analytical reports over the inventory data.
No commands exist here — every endpoint is an idempotent `GET` request.

---

## Architecture

All reports follow the standard Application-layer pipeline:

```
Controller (ISender)
  → MediatR Pipeline (Logging → Performance → Authorization → Validation → Handler)
  → IApplicationDbContext (EF Core / Npgsql)
  → Result<T> → IActionResult
```

Reports use `AsNoTracking()` on every query, manual LINQ projections (no `Include()`),
and push all filter criteria to SQL `WHERE` predicates. Post-SQL computation (enum-to-string,
computed fields) is done in C# after the minimal data set is materialised.

---

## Reports

### 1. Inventory Movement Report

**Purpose:** Aggregates StockIn and StockOut quantities per product over an optional date range,
showing opening stock, closing stock, and movement volumes.

| Field | Description |
|---|---|
| `OpeningStock` | `StockBefore` of the earliest transaction in the filtered range |
| `QuantityIn` | Sum of all `StockIn` transaction quantities |
| `QuantityOut` | Sum of all `StockOut` transaction quantities |
| `Adjustment` | Always 0 — the current model records adjustments as StockIn/StockOut |
| `ClosingStock` | `StockAfter` of the latest transaction in the filtered range |

**Filters:** `productId`, `supplierId`, `transactionType` (`StockIn`/`StockOut`), `dateFrom`, `dateTo`

**Strategy:** Filters applied at SQL level; minimal `{ProductId, ProductSku, ProductName, Type, Quantity, StockBefore, StockAfter, TransactionDate}` projection pulled to memory; grouping and opening/closing derivation done in C#.

---

### 2. Stock Balance Report

**Purpose:** Snapshot of every active product's stock level with a computed status label.

| Field | Description |
|---|---|
| `Sku` | Product SKU |
| `ProductName` | Product name |
| `CategoryName` | Name of the assigned category |
| `SupplierName` | Name of the assigned supplier (nullable) |
| `CurrentStock` | Current on-hand quantity |
| `MinimumStock` | Low-stock threshold (reorder level) |
| `StockStatus` | `In Stock` / `Low Stock` / `Out of Stock` |

**Stock status rules:**
- `Out of Stock` — `CurrentStock == 0`
- `Low Stock` — `0 < CurrentStock <= MinimumStock`
- `In Stock` — `CurrentStock > MinimumStock`

**Filters:** Pagination (`pageNumber`, `pageSize`)

**Strategy:** Single query with LEFT JOINs to Categories and Suppliers; `StockStatus` computed in C# after materialisation.

---

### 3. Low Stock Report

**Purpose:** Actionable list of products that need restocking, optionally scoped to a category or supplier.

| Field | Description |
|---|---|
| `Sku` | Product SKU |
| `ProductName` | Product name |
| `CategoryName` | Category of the product |
| `SupplierName` | Preferred supplier (nullable) |
| `CurrentStock` | Current on-hand quantity |
| `LowStockThreshold` | Reorder level configured on the product |
| `StockDeficit` | `LowStockThreshold − CurrentStock` (units to order) |

**Filters:** `categoryId`, `supplierId`, pagination

**Strategy:** `WHERE CurrentStock <= LowStockThreshold` pushed to SQL; optional category/supplier filters as additional `WHERE` predicates; LEFT JOINs to Categories and Suppliers; sorted by `CurrentStock ASC, Name ASC`.

---

### 4. Product Report

**Purpose:** Full product catalog with category and supplier names, pricing, and stock levels.
Useful for catalog audits and export.

| Field | Description |
|---|---|
| `Sku` | Product SKU |
| `Name` | Product name |
| `Description` | Optional description |
| `CategoryName` | Category name |
| `SupplierName` | Supplier name (nullable) |
| `Price` | Selling price (decimal) |
| `CostPrice` | Cost/purchase price (nullable decimal) |
| `CurrentStock` | On-hand quantity |
| `LowStockThreshold` | Reorder level |
| `Status` | `Active` / `Inactive` / `Discontinued` |

**Filters:** `search` (name/SKU contains), `categoryId`, `supplierId`, `status`, pagination

**Strategy:** `search` normalised to lower-case before querying; case-insensitive `Contains` on `Name` and `Sku.Value`; LEFT JOINs to Categories and Suppliers; `Status` enum converted to string after materialisation.

---

### 5. Supplier Report

**Purpose:** Supplier master list with active product counts — useful for procurement analysis.

| Field | Description |
|---|---|
| `Name` | Supplier name |
| `Email` | Contact email |
| `Phone` | Contact phone (nullable) |
| `ContactPerson` | Primary contact (nullable) |
| `ActiveProductsCount` | Count of non-deleted `Active` products linked to this supplier |
| `Status` | Always `"Active"` (global soft-delete filter excludes deleted suppliers) |

**Filters:** None (returns all non-deleted suppliers)

**Strategy:** Two queries — one `GROUP BY` aggregate for product counts, one SELECT for supplier data — joined in C# via dictionary lookup (O(1) per row). Avoids N+1 without a complex join.

---

## API Endpoints

All endpoints are under `GET /api/v1/reports/`.

| Endpoint | Query Parameters |
|---|---|
| `inventory-movement` | `productId?`, `supplierId?`, `transactionType?`, `dateFrom?`, `dateTo?` |
| `stock-balance` | `pageNumber` (default 1), `pageSize` (default 20, max 100) |
| `low-stock` | `categoryId?`, `supplierId?`, `pageNumber` (default 1), `pageSize` (default 20, max 100) |
| `products` | `search?`, `categoryId?`, `supplierId?`, `status?`, `pageNumber` (default 1), `pageSize` (default 20, max 100) |
| `suppliers` | _(none)_ |

Validation failures return `422 Unprocessable Entity` with a structured `ProblemDetails` body.

---

## Query Optimisation

- **`AsNoTracking()`** on every query — no change-tracking overhead for read-only reports.
- **Minimal projection** — only the columns required for each report's response are selected from the database.
- **No `Include()`** — related entity names (Category, Supplier) are resolved via explicit LINQ LEFT JOINs, not eager loading. No `ProductImage` rows are ever loaded.
- **SQL-level filtering** — all `WHERE` predicates (`DateFrom`, `DateTo`, `CategoryId`, `SupplierId`, `ProductId`, search term, `Status`) are pushed to the database engine. No client-side post-filtering.
- **Two-query pattern (Supplier Report)** — one `GROUP BY` aggregate + one `SELECT`, joined in C# with a dictionary. Eliminates N+1 and avoids a complex SQL JOIN with aggregation.
- **In-memory aggregation (Inventory Movement)** — date-range and filter predicates execute in SQL; grouping and opening/closing stock derivation run in C# on the already-filtered minimal data set. Safe for typical date ranges; for very large datasets, consider a pre-aggregated materialized view.

---

## Recommended Database Indexes

| Table | Columns | Benefit |
|---|---|---|
| `inventory_transactions` | `(product_id, transaction_date)` | Filters in Inventory Movement Report |
| `inventory_transactions` | `(supplier_id, transaction_date)` | Supplier filter in Inventory Movement Report |
| `inventory_transactions` | `(transaction_date)` | Date-range scans without product/supplier filter |
| `products` | `(supplier_id, status)` | Active product count aggregation in Supplier Report |
| `products` | `(category_id, current_stock, minimum_stock)` | Low Stock Report category filter + threshold comparison |
| `products` | `(current_stock, minimum_stock)` | Stock Balance and Low Stock threshold filter |
| `products` | `LOWER(name) varchar_pattern_ops` | Case-insensitive search in Product Report |

The `products` table already has a partial unique index on `sku` (active only).
A `pg_trgm` GIN index on `LOWER(name)` would accelerate substring search (`LIKE '%keyword%'`).

---

## Future Export Strategy

> **Note:** Export is **not implemented**. This section documents the recommended approach.

All five reports are designed for export readiness:

1. **CSV / Excel**: Replace the `PagedResult<T>` controller action with an overloaded endpoint
   accepting `?format=csv` or `?format=xlsx`. The handler returns `IReadOnlyList<T>` or a stream.
   A dedicated `IReportExporter` service in Infrastructure handles serialisation.

2. **Streaming large datasets**: For reports with millions of rows, use EF Core's `AsAsyncEnumerable()`
   with a streaming `CsvWriter` to avoid materialising the full result set in memory.

3. **Background export**: For reports that take >1s, dispatch a background job (via MediatR
   notifications or a `BackgroundService`), write the file to blob storage, and return a job ID.
   The client polls `GET /api/v1/exports/{jobId}/status` until the file is ready for download.

---

## Future Redis Caching Strategy

> **Note:** Caching is **not implemented**.

| Report | Recommended TTL | Invalidation trigger |
|---|---|---|
| `GetInventoryMovementReport` | 2–5 min | Any StockIn / StockOut / StockAdjustment event |
| `GetStockBalanceReport` | 1–2 min | Any StockIn / StockOut / StockAdjustment event |
| `GetLowStockReport` | 1–2 min | Any StockIn / StockOut / StockAdjustment event |
| `GetProductReport` | 5 min | Product create / update / delete; Category/Supplier mutate |
| `GetSupplierReport` | 5–10 min | Supplier create / delete; Product create / delete / status change |

Cache keys must incorporate **all query parameters** (search, filters, page, page size) to prevent
stale results across different filter combinations. A cache-aside decorator on the `IQueryHandler`
implementations is the recommended pattern.
