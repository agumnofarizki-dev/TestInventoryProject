# Inventory Module

The Inventory module handles all stock movement operations and provides read-only views of current stock levels and transaction history. Unlike the CRUD-oriented Product/Category/Supplier modules, every write operation here is a **business transaction**: it atomically updates both `Product.CurrentStock` and creates an `InventoryTransaction` audit record.

---

## Endpoints

| Method | Path                                  | Description                                |
|--------|---------------------------------------|--------------------------------------------|
| POST   | `/api/v1/inventory/stock-in`          | Record stock receipt, increase stock       |
| POST   | `/api/v1/inventory/stock-out`         | Record stock dispatch, decrease stock      |
| POST   | `/api/v1/inventory/adjustment`        | Adjust stock up or down with a reason      |
| GET    | `/api/v1/inventory/current-stock`     | Paginated list of products + stock levels  |
| GET    | `/api/v1/inventory/history`           | Paginated, filtered transaction history    |

---

## Feature Slices

```
Features/Inventory/
├── StockIn/          — StockInCommand, StockInHandler, StockInValidator, StockInRequest/Response
├── StockOut/         — StockOutCommand, StockOutHandler, StockOutValidator, StockOutRequest/Response
├── StockAdjustment/  — StockAdjustmentCommand, handler routes to StockIn/StockOut via IsIncrease flag
├── GetCurrentStock/  — init-property response, ProjectTo<T>, paginated
├── GetStockHistory/  — init-property response, ProjectTo<T>, filtered + paginated + date-desc sorted
└── Common/
    ├── Mappings/
    │   └── InventoryProfile.cs   — Product→GetCurrentStockResponse, InventoryTransaction→GetStockHistoryResponse
    └── README.md
```

---

## Domain Integration

### Write path

All write handlers share this pattern:

1. Load `Product` via `FirstOrDefaultAsync` (soft-delete filter excludes deleted ones automatically).
2. Return `Error.NotFound(...)` if absent.
3. Call the domain method (`Product.StockIn` / `Product.StockOut`). StockOut throws `InsufficientStockException` — caught in the handler and converted to `Error.Validation(...)` → 422.
4. Add the returned `InventoryTransaction` to `_context.InventoryTransactions`.
5. Call `SaveChangesAsync()` — atomically saves both changes.

### Stock Adjustment

Routes through existing domain methods (no new `TransactionType` value needed):

- `IsIncrease = true`  → `product.StockIn(quantity, null, null, reason, ...)`
- `IsIncrease = false` → `product.StockOut(quantity, null, reason, ...)` (catches `InsufficientStockException`)

The `Reason` is stored in `Notes`. `StockAdjustmentResponse.TransactionType` shows `"StockIn"` or `"StockOut"`.

### Read path

Both `GetCurrentStock` and `GetStockHistory` use `AsNoTracking().ProjectTo<T>().ToListAsync()`.

**Key mappings in `InventoryProfile`:**

| Source | Target | Expression |
|--------|--------|------------|
| `Product.Sku` | `Sku` | `s.Sku.Value` |
| `Product.Status` | `Status` | `s.Status.ToString()` |
| `Product.CurrentStock` | `IsLowStock` | `s.CurrentStock <= s.LowStockThreshold` |
| `InventoryTransaction.Type` | `Type` | `s.Type.ToString()` |

---

## Shared types in this folder:
- `InventoryTransactionDto` — read model returned by transaction queries
- `StockLevelDto` — current stock level projection per product/location
- `InventoryErrors` — static class of typed `Error` constants (`Inventory.InsufficientStock`, `Inventory.ProductNotFound`, etc.)

Do **not** place cross-feature types here. Types needed by more than one feature belong in `Application/Common/` or `Application/Contracts/`.
