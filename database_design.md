# Inventory Management System — Final Database Design

---

## 1. Domain Analysis

The system has five distinct business domains. Each owns a distinct slice of the schema with clean boundaries that align to future microservice extraction.

| Domain | Tables | Future Service Boundary |
|---|---|---|
| Identity & Access | `users`, `refresh_tokens` | Identity Service |
| Catalog | `categories`, `suppliers`, `products`, `product_images` | Catalog Service |
| Inventory Operations | `inventory_transactions` | Inventory Service |
| Audit & Compliance | `audit_logs` | Audit Service |

**Identity & Access Management**
Handles who can access the system, with what permissions, and from which sessions. Stateless JWT authentication requires a persistent token store for refresh token rotation, revocation, and replay attack detection.

**Catalog Management**
Manages master data — categories, suppliers, products, and images. Products are the central entity the entire system revolves around. Images are separated into their own table to avoid bloating the products table with variable-width binary path data.

**Inventory Operations**
An immutable, append-only stock movement ledger. Every StockIn and StockOut is permanently recorded. `current_stock` on the product row is a denormalized aggregate maintained in sync with this ledger for O(1) read performance.

**Audit & Compliance**
Records every significant user action with before/after state. Audit records are written by domain event handlers and are immutable. Never soft-deleted.

---

## 2. Required Database Extensions

```
pg_trgm    — Required for GIN trigram indexes (substring product name search)
             Enable with: CREATE EXTENSION IF NOT EXISTS pg_trgm;
```

`gen_random_uuid()` is a PostgreSQL core function (v13+) — no extension required.

---

## 3. Database Tables

| Table | Reason for Existence |
|---|---|
| `users` | Application identity — credentials, roles, and deactivation metadata |
| `refresh_tokens` | Secure stateless JWT auth with server-side token revocation and replay protection |
| `categories` | Classifies products; drives filtering, reporting, and dashboard charts |
| `suppliers` | Tracks product sourcing; linked to StockIn transactions and products |
| `products` | The central business entity — the catalog of all managed inventory items |
| `product_images` | Multiple images per product without NULLable columns or wide rows on `products` |
| `inventory_transactions` | Immutable stock movement ledger — the source of truth for all inventory history |
| `audit_logs` | Immutable compliance trail — every user action with before/after JSONB state |

---

## 4. Table Details

---

### `users`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `username` | `VARCHAR(100)` | NOT NULL | — | UNIQUE |
| `email` | `VARCHAR(255)` | NOT NULL | — | UNIQUE |
| `password_hash` | `VARCHAR(255)` | NOT NULL | — | — |
| `full_name` | `VARCHAR(255)` | NOT NULL | — | — |
| `role` | `VARCHAR(50)` | NOT NULL | — | CHECK IN ('Admin','WarehouseStaff') |
| `is_active` | `BOOLEAN` | NOT NULL | `true` | — |
| `last_login_at` | `TIMESTAMPTZ` | NULL | — | — |
| `deactivated_at` | `TIMESTAMPTZ` | NULL | — | — |
| `deactivated_by` | `UUID` | NULL | — | FK → `users.id` ON DELETE SET NULL |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `created_by` | `UUID` | NULL | — | FK → `users.id` ON DELETE RESTRICT |
| `updated_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `updated_by` | `UUID` | NULL | — | FK → `users.id` ON DELETE RESTRICT |

**Design notes:**
- `created_by` and `updated_by` are NULLable to support the bootstrapped seed admin whose creator is itself.
- `deactivated_at` / `deactivated_by` bring deactivation to the same audit standard as soft delete on other entities.
- Users are never physically deleted — only deactivated (`is_active = false`). All other tables reference `users.id` with `ON DELETE RESTRICT` or `ON DELETE SET NULL`.

---

### `refresh_tokens`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `user_id` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE CASCADE |
| `family_id` | `UUID` | NOT NULL | — | Equals `id` on first login; copied on every rotation |
| `token` | `VARCHAR(512)` | NOT NULL | — | UNIQUE |
| `expires_at` | `TIMESTAMPTZ` | NOT NULL | — | 7-day window from issuance |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `created_by_ip` | `VARCHAR(45)` | NULL | — | IPv4 or IPv6 |
| `revoked_at` | `TIMESTAMPTZ` | NULL | — | NULL = active; set on logout or rotation |
| `revoked_by_ip` | `VARCHAR(45)` | NULL | — | — |
| `replaced_by_id` | `UUID` | NULL | — | FK → `refresh_tokens.id` ON DELETE SET NULL |

**Design notes:**
- `family_id` is the key security column. All tokens issued from the same login session share one `family_id`. A replay attack triggers `UPDATE refresh_tokens SET revoked_at = now() WHERE family_id = $1` — a single indexed write revoking the entire compromised session chain.
- `replaced_by_id` is a self-referential FK enabling programmatic forward chain traversal.
- Active token condition: `revoked_at IS NULL AND expires_at > now()`.

---

### `categories`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `name` | `VARCHAR(100)` | NOT NULL | — | Partial unique (active only) |
| `description` | `TEXT` | NULL | — | — |
| `is_deleted` | `BOOLEAN` | NOT NULL | `false` | — |
| `deleted_at` | `TIMESTAMPTZ` | NULL | — | — |
| `deleted_by` | `UUID` | NULL | — | FK → `users.id` ON DELETE SET NULL |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `created_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |
| `updated_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `updated_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |

---

### `suppliers`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `name` | `VARCHAR(255)` | NOT NULL | — | — |
| `email` | `VARCHAR(255)` | NOT NULL | — | Partial unique (active only) |
| `phone` | `VARCHAR(50)` | NULL | — | — |
| `address` | `TEXT` | NULL | — | — |
| `is_deleted` | `BOOLEAN` | NOT NULL | `false` | — |
| `deleted_at` | `TIMESTAMPTZ` | NULL | — | — |
| `deleted_by` | `UUID` | NULL | — | FK → `users.id` ON DELETE SET NULL |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `created_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |
| `updated_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `updated_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |

---

### `products`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `sku` | `VARCHAR(100)` | NOT NULL | — | Partial unique (active only) |
| `barcode` | `VARCHAR(100)` | NULL | — | Partial unique (active, non-null) |
| `name` | `VARCHAR(255)` | NOT NULL | — | — |
| `description` | `TEXT` | NULL | — | — |
| `category_id` | `UUID` | NOT NULL | — | FK → `categories.id` ON DELETE RESTRICT |
| `supplier_id` | `UUID` | NOT NULL | — | FK → `suppliers.id` ON DELETE RESTRICT |
| `unit` | `VARCHAR(50)` | NOT NULL | — | pcs, kg, liter, box, etc. |
| `purchase_price` | `NUMERIC(18,2)` | NOT NULL | — | CHECK >= 0 |
| `selling_price` | `NUMERIC(18,2)` | NOT NULL | — | CHECK >= purchase_price |
| `current_stock` | `INTEGER` | NOT NULL | `0` | CHECK >= 0 |
| `minimum_stock` | `INTEGER` | NOT NULL | `0` | CHECK >= 0 |
| `status` | `VARCHAR(50)` | NOT NULL | `'Active'` | CHECK IN ('Active','Inactive','Discontinued') |
| `is_deleted` | `BOOLEAN` | NOT NULL | `false` | — |
| `deleted_at` | `TIMESTAMPTZ` | NULL | — | — |
| `deleted_by` | `UUID` | NULL | — | FK → `users.id` ON DELETE SET NULL |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `created_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |
| `updated_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `updated_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |

**Named check constraints:**

| Constraint Name | Expression |
|---|---|
| `chk_products_purchase_price` | `purchase_price >= 0` |
| `chk_products_selling_price` | `selling_price >= purchase_price` |
| `chk_products_current_stock` | `current_stock >= 0` |
| `chk_products_minimum_stock` | `minimum_stock >= 0` |
| `chk_products_status` | `status IN ('Active','Inactive','Discontinued')` |

**Design notes:**
- `current_stock` is a denormalized aggregate updated atomically with every `inventory_transaction` INSERT inside the same `SaveChangesAsync`. This makes stock reads O(1) instead of requiring a SUM over potentially millions of transaction rows.
- `NUMERIC(18,2)` for prices — floating-point types cannot represent monetary values exactly. `NUMERIC` is exact decimal arithmetic.

---

### `product_images`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `product_id` | `UUID` | NOT NULL | — | FK → `products.id` ON DELETE CASCADE |
| `image_path` | `VARCHAR(500)` | NOT NULL | — | Relative path: `/images/products/abc.jpg` |
| `is_primary` | `BOOLEAN` | NOT NULL | `false` | Partial unique per product |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | — |
| `created_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |

**Design notes:**
- Partial unique index `uix_product_images_primary` on `(product_id) WHERE is_primary = true` enforces at the database level that at most one image per product can be primary. Without this, concurrent inserts could produce multiple primary images.
- ON DELETE CASCADE — images have no independent existence. Physical product removal (safety net only; soft delete is standard) cascades to images.
- No `updated_at` — images are replaced, not updated. Old record is deleted; new record is inserted.

---

### `inventory_transactions`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `product_id` | `UUID` | NOT NULL | — | FK → `products.id` ON DELETE RESTRICT |
| `product_sku` | `VARCHAR(100)` | NOT NULL | — | Denormalized snapshot at time of transaction |
| `product_name` | `VARCHAR(255)` | NOT NULL | — | Denormalized snapshot at time of transaction |
| `transaction_type` | `VARCHAR(50)` | NOT NULL | — | CHECK IN ('StockIn','StockOut') |
| `quantity` | `INTEGER` | NOT NULL | — | CHECK > 0 |
| `stock_before` | `INTEGER` | NOT NULL | — | Snapshot of stock BEFORE this transaction |
| `stock_after` | `INTEGER` | NOT NULL | — | Snapshot of stock AFTER this transaction |
| `reference_number` | `VARCHAR(100)` | NULL | — | PO number, GRN, delivery note |
| `notes` | `TEXT` | NULL | — | Operator notes |
| `supplier_id` | `UUID` | NULL | — | FK → `suppliers.id` ON DELETE RESTRICT |
| `transaction_date` | `TIMESTAMPTZ` | NOT NULL | `now()` | Business date of the stock movement |
| `created_at` | `TIMESTAMPTZ` | NOT NULL | `now()` | System record creation time |
| `created_by` | `UUID` | NOT NULL | — | FK → `users.id` ON DELETE RESTRICT |

**Named check constraints:**

| Constraint Name | Expression |
|---|---|
| `chk_txn_type` | `transaction_type IN ('StockIn','StockOut')` |
| `chk_txn_quantity` | `quantity > 0` |
| `chk_txn_stock_before` | `stock_before >= 0` |
| `chk_txn_stock_after` | `stock_after >= 0` |
| `chk_txn_stock_arithmetic` | `(transaction_type = 'StockIn' AND stock_after = stock_before + quantity) OR (transaction_type = 'StockOut' AND stock_after = stock_before - quantity)` |

**Design notes:**
- `product_sku` and `product_name` are intentional denormalizations. The transaction history query never needs to join to `products` for its two most-displayed columns. If a product is soft-deleted, the transaction still carries meaningful human-readable context — the event store pattern.
- `chk_txn_stock_arithmetic` enforces the mathematical relationship between all stock-related columns. A bug in the application layer cannot produce an inconsistent ledger — the database rejects the row.
- `transaction_date` (business date) is distinct from `created_at` (system timestamp) — allows backdating corrections while preserving the system audit timestamp.
- This table is designed for future RANGE partitioning by `transaction_date`. Create it as a partitioned table from day one.
- No `updated_at` / `is_deleted` — transactions are immutable. Errors are corrected by compensating transactions.

---

### `audit_logs`

| Column | Type | Nullable | Default | Constraint |
|---|---|---|---|---|
| `id` | `UUID` | NOT NULL | `gen_random_uuid()` | PK |
| `user_id` | `UUID` | NULL | — | FK → `users.id` ON DELETE SET NULL |
| `user_name` | `VARCHAR(255)` | NOT NULL | — | Denormalized snapshot — persists even if user is removed |
| `action` | `VARCHAR(100)` | NOT NULL | — | CHECK IN ('Login','Logout','Create','Update','Delete','StockIn','StockOut') |
| `entity_type` | `VARCHAR(100)` | NULL | — | Service-scoped: `catalog.Product`, `inventory.Transaction`, etc. |
| `entity_id` | `UUID` | NULL | — | NULL for Login/Logout |
| `old_values` | `JSONB` | NULL | — | State BEFORE the change — NULL for Create/Login |
| `new_values` | `JSONB` | NULL | — | State AFTER the change — NULL for Delete/Login |
| `ip_address` | `VARCHAR(45)` | NULL | — | IPv4 or IPv6 |
| `timestamp` | `TIMESTAMPTZ` | NOT NULL | `now()` | When the action occurred |

**Design notes:**
- `user_name` is denormalized to capture the actor's identity at the time of the action. Joining to `users` would give the current name, not the historical name.
- `entity_type` uses a service-scoped naming convention (`catalog.Product`, `catalog.Category`, `inventory.Transaction`, `identity.User`). When microservices are adopted, the originating service is immediately identifiable from the prefix.
- `JSONB` for `old_values`/`new_values` — schema evolution never requires an `ALTER TABLE`. New fields on entities are captured automatically. JSONB is indexed and queryable for content-based audit searches.
- This table is designed for future RANGE partitioning by `timestamp`.
- No `updated_at` / `is_deleted` — audit records are immutable append-only.

---

## 5. Relationships

### One-to-Many (Complete)

| Parent | Child | FK Column | Description |
|---|---|---|---|
| `users` | `refresh_tokens` | `user_id` | One user — many active sessions across devices |
| `users` | `audit_logs` | `user_id` | One user — many auditable actions over time |
| `users` | `inventory_transactions` | `created_by` | One user — many stock movements performed |
| `categories` | `products` | `category_id` | One category — many products |
| `suppliers` | `products` | `supplier_id` | One supplier — many products |
| `suppliers` | `inventory_transactions` | `supplier_id` | One supplier — many StockIn delivery records |
| `products` | `product_images` | `product_id` | One product — many images |
| `products` | `inventory_transactions` | `product_id` | One product — many stock movements |
| `refresh_tokens` | `refresh_tokens` | `replaced_by_id` | Self-referential token rotation chain |

### Many-to-Many
None. Products belong to exactly one Category and one primary Supplier. The schema accommodates a future `product_suppliers` junction table without breaking changes.

---

## 6. Primary Keys

All tables: `UUID NOT NULL DEFAULT gen_random_uuid()`.

**Why UUID over BIGSERIAL/IDENTITY:**
- No enumeration attacks — `/api/products/1`, `/2`, `/3` is impossible
- Distributed generation — no sequence contention across application instances
- Merge-safe — test-to-production data migrations never collide
- Native PostgreSQL function — no extension required

---

## 7. Foreign Keys

| Table.Column | References | ON DELETE | Rationale |
|---|---|---|---|
| `refresh_tokens.user_id` | `users.id` | CASCADE | Tokens have no independent existence |
| `refresh_tokens.replaced_by_id` | `refresh_tokens.id` | SET NULL | Chain reference — null if replacement is cleaned up |
| `categories.created_by` | `users.id` | RESTRICT | Never delete a user who created records |
| `categories.updated_by` | `users.id` | RESTRICT | Same |
| `categories.deleted_by` | `users.id` | SET NULL | Deletion fact persists even if actor is removed |
| `suppliers.*_by` | `users.id` | Same pattern as categories | — |
| `products.category_id` | `categories.id` | RESTRICT | Product cannot exist without a category |
| `products.supplier_id` | `suppliers.id` | RESTRICT | Product cannot exist without a supplier |
| `products.*_by` | `users.id` | Same pattern as categories | — |
| `product_images.product_id` | `products.id` | CASCADE | Images have no independent existence |
| `product_images.created_by` | `users.id` | RESTRICT | Accountability |
| `inventory_transactions.product_id` | `products.id` | RESTRICT | Transaction history must never be orphaned |
| `inventory_transactions.supplier_id` | `suppliers.id` | RESTRICT | Supplier provenance must remain intact |
| `inventory_transactions.created_by` | `users.id` | RESTRICT | Operator accountability |
| `audit_logs.user_id` | `users.id` | SET NULL | Audit persists; `user_name` retains the identity |
| `users.deactivated_by` | `users.id` | SET NULL | Deactivating admin may themselves be deactivated |
| `users.created_by` | `users.id` | RESTRICT | — |
| `users.updated_by` | `users.id` | RESTRICT | — |

---

## 8. Unique Constraints

| Table | Column(s) | Type | Condition | Reason |
|---|---|---|---|---|
| `users` | `username` | Standard UNIQUE | — | Global uniqueness — users are never deleted |
| `users` | `email` | Standard UNIQUE | — | Global uniqueness |
| `refresh_tokens` | `token` | Standard UNIQUE | — | Every auth request looks up by raw token value |
| `categories` | `name` | Partial UNIQUE | `WHERE is_deleted = false` | Soft-deleted names can be reused |
| `suppliers` | `email` | Partial UNIQUE | `WHERE is_deleted = false` | Same rationale |
| `products` | `sku` | Partial UNIQUE | `WHERE is_deleted = false` | SKU unique among active products |
| `products` | `barcode` | Partial UNIQUE | `WHERE is_deleted = false AND barcode IS NOT NULL` | Barcode unique among active, barcoded products |
| `product_images` | `product_id` | Partial UNIQUE | `WHERE is_primary = true` | Database-enforced single primary image per product |

---

## 9. Check Constraints

| Table | Constraint Name | Expression |
|---|---|---|
| `users` | `chk_users_role` | `role IN ('Admin','WarehouseStaff')` |
| `products` | `chk_products_purchase_price` | `purchase_price >= 0` |
| `products` | `chk_products_selling_price` | `selling_price >= purchase_price` |
| `products` | `chk_products_current_stock` | `current_stock >= 0` |
| `products` | `chk_products_minimum_stock` | `minimum_stock >= 0` |
| `products` | `chk_products_status` | `status IN ('Active','Inactive','Discontinued')` |
| `inventory_transactions` | `chk_txn_type` | `transaction_type IN ('StockIn','StockOut')` |
| `inventory_transactions` | `chk_txn_quantity` | `quantity > 0` |
| `inventory_transactions` | `chk_txn_stock_before` | `stock_before >= 0` |
| `inventory_transactions` | `chk_txn_stock_after` | `stock_after >= 0` |
| `inventory_transactions` | `chk_txn_stock_arithmetic` | `(transaction_type = 'StockIn' AND stock_after = stock_before + quantity) OR (transaction_type = 'StockOut' AND stock_after = stock_before - quantity)` |

---

## 10. Indexes

### Naming Convention
- Regular indexes: `ix_{table}_{columns}`
- Unique indexes: `uix_{table}_{columns}`
- Partial unique indexes: `uix_{table}_{columns}_active` or `uix_{table}_{columns}_primary`

---

### `users`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `uix_users_username` | UNIQUE | `username` | — | Fast login lookup |
| `uix_users_email` | UNIQUE | `email` | — | Fast email lookup |
| `ix_users_role` | B-Tree | `role` | — | Admin screens filter by role |
| `ix_users_is_active` | B-Tree | `is_active` | — | Filter active/inactive users |

---

### `refresh_tokens`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `uix_refresh_tokens_token` | UNIQUE | `token` | — | Every auth request does a token value lookup |
| `ix_refresh_tokens_family_id` | B-Tree | `family_id` | — | O(1) family revocation on replay attack |
| `ix_refresh_tokens_user_active` | Partial B-Tree | `user_id` | `WHERE revoked_at IS NULL` | Find active sessions per user (logout-all) |
| `ix_refresh_tokens_expires_at` | B-Tree | `expires_at` | — | Expired token cleanup by BackgroundService |

---

### `categories`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `uix_categories_name_active` | Partial UNIQUE | `name` | `WHERE is_deleted = false` | Soft-delete-safe name uniqueness |

*No standalone `is_deleted` index — low-cardinality boolean on a small table. Sequential scan is faster.*

---

### `suppliers`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `uix_suppliers_email_active` | Partial UNIQUE | `email` | `WHERE is_deleted = false` | Soft-delete-safe email uniqueness |
| `ix_suppliers_name` | B-Tree | `name` | — | Search and sort by supplier name |

---

### `products`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `uix_products_sku_active` | Partial UNIQUE | `sku` | `WHERE is_deleted = false` | SKU uniqueness |
| `uix_products_barcode_active` | Partial UNIQUE | `barcode` | `WHERE is_deleted = false AND barcode IS NOT NULL` | Barcode uniqueness |
| `ix_products_category_id` | B-Tree | `category_id` | — | Filter products by category |
| `ix_products_supplier_id` | B-Tree | `supplier_id` | — | Filter products by supplier |
| `ix_products_status_deleted` | B-Tree | `(is_deleted, status)` | — | Most common list query: active, non-deleted |
| `ix_products_low_stock` | Partial B-Tree | `(current_stock, minimum_stock)` | `WHERE is_deleted = false` | Low stock detection without full scan |
| `ix_products_name_trgm` | GIN (pg_trgm) | `name` | — | `LIKE '%term%'` substring search; requires pg_trgm extension |

---

### `product_images`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `uix_product_images_primary` | Partial UNIQUE | `product_id` | `WHERE is_primary = true` | DB-enforced single primary image per product |
| `ix_product_images_product_id` | B-Tree | `product_id` | — | Every product detail query fetches its images |

---

### `inventory_transactions`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `ix_txn_product_date` | B-Tree | `(product_id, transaction_date DESC)` | — | Most common: per-product history newest-first |
| `ix_txn_transaction_date` | B-Tree | `transaction_date DESC` | — | Date range filtering and sorting |
| `ix_txn_type_date` | B-Tree | `(transaction_type, transaction_date DESC)` | — | Dashboard monthly StockIn/StockOut chart aggregations |
| `ix_txn_supplier_id` | B-Tree | `supplier_id` | — | Filter transactions by supplier |
| `ix_txn_created_by` | B-Tree | `created_by` | — | Filter transactions by operator |
| `ix_txn_product_type_date` | B-Tree | `(product_id, transaction_type, transaction_date DESC)` | — | Stock movement report per product per type |

*Partitioning note: Design this table as RANGE partitioned by `transaction_date` (monthly) from the beginning. Retrofitting partitioning on a large existing table is a painful multi-hour migration.*

---

### `audit_logs`

| Name | Type | Columns | Condition | Reason |
|---|---|---|---|---|
| `ix_audit_entity` | B-Tree | `(entity_type, entity_id)` | — | All audit records for a specific entity |
| `ix_audit_user_id` | B-Tree | `user_id` | — | All actions by a specific user |
| `ix_audit_timestamp` | B-Tree | `timestamp DESC` | — | Time-sorted audit queries |
| `ix_audit_action_timestamp` | B-Tree | `(action, timestamp DESC)` | — | Filter by action type within a time range |
| `ix_audit_ip_address` | B-Tree | `ip_address` | — | Security forensics: all actions from a given IP |
| `ix_audit_old_values` | GIN | `old_values` | — | Optional; enable when JSONB content search is needed |
| `ix_audit_new_values` | GIN | `new_values` | — | Optional; enable when JSONB content search is needed |

*Partitioning note: Design this table as RANGE partitioned by `timestamp` from the beginning.*

---

## 11. Soft Delete Strategy

Applied to: `categories`, `suppliers`, `products`.
Not applied to: `users` (deactivated), `refresh_tokens` (revoked), `inventory_transactions` (immutable), `audit_logs` (immutable), `product_images` (replaced).

| Column | Type | Rule |
|---|---|---|
| `is_deleted` | `BOOLEAN NOT NULL DEFAULT false` | EF Core global query filter: `HasQueryFilter(x => !x.IsDeleted)` automatically excludes deleted records from all standard queries |
| `deleted_at` | `TIMESTAMPTZ NULL` | Set by application at deletion time. Enables recovery queries: "everything deleted in the last 30 days" |
| `deleted_by` | `UUID NULL FK → users.id ON DELETE SET NULL` | Records the actor. SET NULL if the actor is removed — deletion fact is preserved via `deleted_at` |

**Why not physical delete?**
`inventory_transactions.product_id` is `ON DELETE RESTRICT`. Physically deleting a product is blocked by the database unless all its transaction history is first deleted — which destroys the stock ledger. Soft delete preserves the ledger, enables recovery, and satisfies all referential integrity constraints.

---

## 12. Audit Strategy

Applied to: `users`, `categories`, `suppliers`, `products`.

| Column | Type | Rule |
|---|---|---|
| `created_at` | `TIMESTAMPTZ NOT NULL DEFAULT now()` | Set at INSERT. Immutable. Set explicitly by application, not by trigger. |
| `created_by` | `UUID NOT NULL FK → users.id` | Set from `ICurrentUserService` at INSERT. Immutable. |
| `updated_at` | `TIMESTAMPTZ NOT NULL DEFAULT now()` | Set by application on every UPDATE. |
| `updated_by` | `UUID NOT NULL FK → users.id` | Set from `ICurrentUserService` on every UPDATE. |

**Why application-layer setting, not database triggers?**
Triggers bypass EF Core change tracking, execute outside the unit of work, cannot access `ICurrentUserService`, and are invisible during code review. Application-layer setting is explicit, testable via mock `ICurrentUserService`, and participates in the transaction.

---

## 13. Optimistic Concurrency

PostgreSQL's built-in `xmin` system column is used. Every row carries `xmin` — the transaction ID of the last INSERT or UPDATE — maintained automatically by PostgreSQL with zero schema overhead.

EF Core Npgsql maps this via `.UseXminAsConcurrencyToken()`. On every UPDATE:

```sql
UPDATE products SET name = $1, updated_at = $2, ...
WHERE id = $3 AND xmin = $4
```

If another transaction modified the row since the current session read it, `xmin` has changed. EF Core detects 0 rows affected and throws `DbUpdateConcurrencyException`, caught by the Infrastructure layer and mapped to `HTTP 409 Conflict`.

**Applied to:** `users`, `categories`, `suppliers`, `products`.
**Not applied to:** `inventory_transactions`, `audit_logs` (append-only), `product_images` (replaced, not updated), `refresh_tokens` (single-writer per token).

**Why `xmin` over a manual `row_version` column?**
A manual `BYTEA` column requires either a trigger (adds complexity) or explicit application management (easy to forget). `xmin` is automatic, always correct, and requires zero DDL columns.

---

## 14. Redis Cache Strategy

All cache keys use the `inventory:` namespace prefix for service isolation and scoped SCAN operations.

| Data | Cache Key | TTL | Invalidation Trigger |
|---|---|---|---|
| Dashboard summary | `inventory:dashboard:summary` | 5 min | ProductCreated/Updated/Deleted, StockIn/Out |
| Low stock products | `inventory:products:low-stock` | 5 min | StockIn/Out, ProductCreated/Updated/Deleted |
| Category list | `inventory:categories:all` | 5 min | CategoryCreated/Updated/Deleted |
| Supplier list | `inventory:suppliers:all` | 5 min | SupplierCreated/Updated/Deleted |
| Product list (parameterized) | `inventory:products:list:{filter_hash}` | 5 min | Any ProductCreated/Updated/Deleted |
| Single product | `inventory:products:{id}` | 5 min | ProductUpdated, StockIn/Out |

**Never cached:** `inventory_transactions`, `audit_logs`, authentication operations.

**Invalidation mechanism:** Domain event handlers call `ICacheService.RemoveByPrefixAsync("inventory:products:list:")` for list invalidation. Single-entity keys are invalidated by exact key. The `inventory:` namespace prefix ensures SCAN operations do not traverse unrelated keys in future multi-service Redis deployments.

**BackgroundService interaction:**
- `LowStockMonitorService` — writes `inventory:products:low-stock` every 5 minutes
- `DashboardCacheRefreshService` — pre-warms `inventory:dashboard:summary` proactively
- Domain event handlers — invalidate specific keys after mutations

---

## 15. CQRS Strategy

### Write Model
- EF Core with full change tracking
- Loads minimum necessary aggregate for business rule validation
- Protects concurrent writes via `xmin` optimistic concurrency
- `inventory_transactions` INSERT + `products.current_stock` UPDATE are atomic in the same `SaveChangesAsync`
- Raises domain events post-save for cache invalidation and audit trail

### Read Model
- EF Core with `.AsNoTracking()` on all queries
- Projects to DTOs via `AutoMapper.ProjectTo<>()` — generates optimal SELECT with only needed columns
- Ardalis.Specification builds all filtering, sorting, and pagination
- Cache Aside via `CachingBehavior` MediatR pipeline for all `ICacheableQuery<T>` implementations

### Expensive Queries and Mitigations

| Query | Expense | Mitigation |
|---|---|---|
| Dashboard summary | High — 5+ aggregations | Redis + BackgroundService pre-warm |
| Monthly chart aggregations | Medium — GROUP BY month | `ix_txn_type_date` compound index |
| Transaction history (all filters) | Medium — multi-filter large table | `ix_txn_product_date` + Specification composition |
| Inventory value by category | High at scale — JOIN + SUM | Redis cache; future: `dashboard_snapshots` read model table |
| Low stock detection | Low-medium | `ix_products_low_stock` partial index + BackgroundService |
| Audit log search | Medium — large append-only table | `ix_audit_entity` + time-based cursor pagination |

---

## 16. ERD

```mermaid
erDiagram
    users {
        UUID id PK
        VARCHAR username UK
        VARCHAR email UK
        VARCHAR password_hash
        VARCHAR full_name
        VARCHAR role
        BOOLEAN is_active
        TIMESTAMPTZ last_login_at
        TIMESTAMPTZ deactivated_at
        UUID deactivated_by FK
        TIMESTAMPTZ created_at
        UUID created_by FK
        TIMESTAMPTZ updated_at
        UUID updated_by FK
    }

    refresh_tokens {
        UUID id PK
        UUID user_id FK
        UUID family_id
        VARCHAR token UK
        TIMESTAMPTZ expires_at
        TIMESTAMPTZ created_at
        VARCHAR created_by_ip
        TIMESTAMPTZ revoked_at
        VARCHAR revoked_by_ip
        UUID replaced_by_id FK
    }

    categories {
        UUID id PK
        VARCHAR name
        TEXT description
        BOOLEAN is_deleted
        TIMESTAMPTZ deleted_at
        UUID deleted_by FK
        TIMESTAMPTZ created_at
        UUID created_by FK
        TIMESTAMPTZ updated_at
        UUID updated_by FK
    }

    suppliers {
        UUID id PK
        VARCHAR name
        VARCHAR email
        VARCHAR phone
        TEXT address
        BOOLEAN is_deleted
        TIMESTAMPTZ deleted_at
        UUID deleted_by FK
        TIMESTAMPTZ created_at
        UUID created_by FK
        TIMESTAMPTZ updated_at
        UUID updated_by FK
    }

    products {
        UUID id PK
        VARCHAR sku
        VARCHAR barcode
        VARCHAR name
        TEXT description
        UUID category_id FK
        UUID supplier_id FK
        VARCHAR unit
        NUMERIC purchase_price
        NUMERIC selling_price
        INTEGER current_stock
        INTEGER minimum_stock
        VARCHAR status
        BOOLEAN is_deleted
        TIMESTAMPTZ deleted_at
        UUID deleted_by FK
        TIMESTAMPTZ created_at
        UUID created_by FK
        TIMESTAMPTZ updated_at
        UUID updated_by FK
    }

    product_images {
        UUID id PK
        UUID product_id FK
        VARCHAR image_path
        BOOLEAN is_primary
        TIMESTAMPTZ created_at
        UUID created_by FK
    }

    inventory_transactions {
        UUID id PK
        UUID product_id FK
        VARCHAR product_sku
        VARCHAR product_name
        VARCHAR transaction_type
        INTEGER quantity
        INTEGER stock_before
        INTEGER stock_after
        VARCHAR reference_number
        TEXT notes
        UUID supplier_id FK
        TIMESTAMPTZ transaction_date
        TIMESTAMPTZ created_at
        UUID created_by FK
    }

    audit_logs {
        UUID id PK
        UUID user_id FK
        VARCHAR user_name
        VARCHAR action
        VARCHAR entity_type
        UUID entity_id
        JSONB old_values
        JSONB new_values
        VARCHAR ip_address
        TIMESTAMPTZ timestamp
    }

    users ||--o{ refresh_tokens : "owns"
    refresh_tokens ||--o| refresh_tokens : "replaced by"
    users ||--o{ audit_logs : "performs"
    users ||--o{ inventory_transactions : "creates"
    categories ||--o{ products : "classifies"
    suppliers ||--o{ products : "primary supplier of"
    suppliers ||--o{ inventory_transactions : "referenced in StockIn"
    products ||--o{ product_images : "has"
    products ||--o{ inventory_transactions : "tracked by"
```

---

## 17. Performance Review

### Potential Bottlenecks

**`inventory_transactions` unbounded growth**
Append-only, never deleted. Reaches millions of rows within months of active use.
- *Short-term:* Compound indexes `ix_txn_type_date` and `ix_txn_product_date`.
- *Long-term:* RANGE partitioning by `transaction_date` (monthly). Design as partitioned table from day one.

**`audit_logs` unbounded growth**
Every CRUD operation generates records.
- *Short-term:* `ix_audit_entity` and `ix_audit_timestamp`.
- *Long-term:* RANGE partitioning by `timestamp`. Archive records older than 24 months.

**Concurrent `current_stock` updates**
Two operators simultaneously performing StockOut on the same product. Optimistic concurrency returns HTTP 409 to the slower writer.
- *Short-term:* Acceptable at current scale.
- *Long-term:* Per-product command queue using `Channel<T>` keyed by `product_id`.

**Dashboard cold-start after Redis restart**
All five aggregation queries fire simultaneously on first request.
- *Mitigation:* `DashboardCacheRefreshService` pre-warms on application startup.

**Product name substring search without `pg_trgm`**
`LIKE '%term%'` causes a full sequential scan without the GIN trigram index.
- *Mitigation:* `ix_products_name_trgm` GIN index. Requires `pg_trgm` extension in first migration.

---

### Future Scaling Path

| Stage | Action |
|---|---|
| Current | Single PostgreSQL primary + Redis + single API instance |
| 10x traffic | Add PostgreSQL read replica. Route all `.AsNoTracking()` queries to read replica. Zero handler code changes — only `ReadDbContext` connection string. |
| 100x transactions | Partition `inventory_transactions` by month and `audit_logs` by month. Add PgBouncer connection pooling in transaction mode. |
| Microservices | Extract Identity, Catalog, Inventory, Audit services. Each owns its PostgreSQL instance. `product_sku`/`product_name` denormalized columns on `inventory_transactions` ensure zero data loss during decomposition. Domain events (currently in-process via `IDomainEventDispatcher`) become message broker events — only the Infrastructure implementation changes. |
| Global scale | Read replicas per region. Redis Cluster with `inventory:` namespace prefix ensuring slot co-location. Partition pruning handles historical query performance automatically. |
