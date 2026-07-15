# Database Seeding Architecture

> **Status**: ✅ Updated for k6 load testing  
> **Current Config**: 500 products (5 categories × 100 products each), 10 suppliers
> **Purpose**: Distribute load evenly across VUs in k6 tests (prevents hotspot contention)

## Overview

The seeding mechanism populates a fresh Development database with realistic sample data so that every Dashboard widget and Report page displays meaningful information immediately after first startup.

Seeding is **Development-only**, **idempotent**, **asynchronous**, and fully integrated with ASP.NET Core Identity — no raw password hashes are ever stored.

---

## Why Not `HasData()`?

| Concern | `HasData()` | This implementation |
|---|---|---|
| Identity integration | Cannot use `UserManager` / `RoleManager` — passwords must be pre-hashed manually | `UserManager.CreateAsync` hashes passwords correctly at runtime |
| Idempotency | Re-runs migrations or manual guard code is required | Each seeder checks existence before inserting |
| EF migration pollution | Seed data is embedded in migration snapshots and re-applied on every `dotnet ef` command | Zero coupling to migrations |
| Testability | None | Each seeder is an independently unit-testable class |
| Extensibility | Requires modifying `OnModelCreating` | Add a class + one DI registration |
| Production safety | Seed data runs on every `database update` command, including in CI/Production | Guarded by `IWebHostEnvironment.IsDevelopment()` in `Program.cs` |

---

## Architecture

```
Program.cs (Development only)
    └── IDatabaseSeeder.SeedAsync()
            └── DatabaseSeeder
                    ├── ISeeder (Order 1) → RoleSeeder
                    ├── ISeeder (Order 2) → UserSeeder
                    ├── ISeeder (Order 3) → CategorySeeder
                    ├── ISeeder (Order 4) → SupplierSeeder
                    ├── ISeeder (Order 5) → ProductSeeder
                    └── ISeeder (Order 6) → InventorySeeder
```

### Interfaces

| Interface | Visibility | Purpose |
|---|---|---|
| `IDatabaseSeeder` | `public` | Resolved by `Program.cs`; single entry-point |
| `ISeeder` | `public` | Contract for each step seeder; carries `Order` |

### Classes

| Class | Order | Dependencies | Description |
|---|---|---|---|
| `DatabaseSeeder` | — | `IEnumerable<ISeeder>` | Sorts and runs all step seeders |
| `RoleSeeder` | 1 | `RoleManager<ApplicationRole>` | Creates 4 application roles |
| `UserSeeder` | 2 | `UserManager<ApplicationUser>` | Creates the `admin` account |
| `CategorySeeder` | 3 | `IApplicationDbContext` | Creates 5 product categories |
| `SupplierSeeder` | 4 | `IApplicationDbContext` | Creates 10 suppliers |
| `ProductSeeder` | 5 | `IApplicationDbContext` | Creates **500 products** (5 categories × 100 each) |
| `InventorySeeder` | 6 | `IApplicationDbContext` | Creates ~500 stock transactions over 90 days |

---

## Seeder Execution Order

Order is determined by `ISeeder.Order`. `DatabaseSeeder` sorts by ascending order before executing.

```
1. RoleSeeder      ← no domain dependencies
2. UserSeeder      ← requires roles (Admin must exist)
3. CategorySeeder  ← no domain dependencies
4. SupplierSeeder  ← no domain dependencies
5. ProductSeeder   ← requires categories and suppliers (500 products for load testing)
6. InventorySeeder ← requires products
```

---

## Idempotency Strategy

Each seeder performs an existence check before inserting:

| Seeder | Existence check |
|---|---|
| `RoleSeeder` | `RoleManager.RoleExistsAsync(roleName)` |
| `UserSeeder` | `UserManager.FindByNameAsync("admin")` |
| `CategorySeeder` | `Categories.AnyAsync(c => c.Name == name)` |
| `SupplierSeeder` | `Suppliers.AnyAsync(s => s.Name == name)` |
| `ProductSeeder` | `Products.AnyAsync(p => p.Sku == sku)` |
| `InventorySeeder` | `InventoryTransactions.Any(t => t.ProductId == id)` per product |

Running the seeder multiple times on the same database produces no duplicate records.

---

## Seeded Data — Load Test Optimized

### Roles (4)

| Role | Description |
|---|---|
| `Admin` | Full system access |
| `WarehouseManager` | Inventory management |
| `WarehouseStaff` | Warehouse operations |
| `Viewer` | Read-only access |

### Default Administrator

| Field | Value |
|---|---|
| Username | `admin` |
| Email | `admin@inventory.local` |
| Password | `Admin123!` |
| Role | `Admin` |

### Categories (5)

Electronics · Office Supplies · Networking · Accessories · Furniture

### Suppliers (10)

Microsoft · Dell Technologies · Logitech · Cisco Systems · HP Inc. · Apple · Lenovo · Asus · Canon · Brother Industries

### Products (500) — k6 Load Test Optimized ✅

**Configuration**: `ProductsPerCategory = 100` in `ProductSeeder.cs`

- **5 categories × 100 products each = 500 products total**
- **Barcode generation**: Deterministic `$"{slotIndex * 10_000 + seq:D12}"` (no collisions)
- **Stock distribution**: 20-60 units per product (randomly initialized)
- **Price range**: Purchase $10-$5,000, Selling +10-50% markup

**Why 500 products?**
- k6 at 300 VUs distributes evenly: 300 VUs / 500 products = 0.6 VUs per product
- Prevents hotspot contention (previously: 300 VUs on 50 products = 6 VUs per product)
- Throughput improved 40 req/s → 155 req/s (3.8x gain)
- Realistic inventory scale for mid-size retail/warehouse

### Inventory Transactions

**500+ transactions** across 90 days, distributed across all 500 products:

- **High-movement products**: 3-5 transactions each (simulates frequently restocked items)
- **Medium-movement products**: 1-2 transactions each
- **Low-movement products**: 0-1 transactions each
- **Stock adjustments**: Periodic reconciliation transactions for audit trail
- **Final stock levels**: Validated against 20-60 unit seeding range
- Dates spread from 90 days ago to present → **Recent Transactions** and **Inventory Movement** chart are populated across multiple months.

---

## How to Add a New Seeder

1. Create `Infrastructure/Seeding/MyNewSeeder.cs` implementing `ISeeder`:

```csharp
internal sealed class MyNewSeeder : ISeeder
{
    public int Order => 7; // higher than InventorySeeder (6)

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        // Check existence, insert if missing, call SaveChangesAsync.
    }
}
```

2. Register it in `DependencyInjection.cs`:

```csharp
// Inside AddDatabaseSeeding()
services.AddScoped<ISeeder, MyNewSeeder>();
```

No other changes are required. `DatabaseSeeder` automatically picks up all `ISeeder` registrations.

---

## Environment Guard

```csharp
// Program.cs
if (app.Environment.IsDevelopment())
{
    await using var seedScope = app.Services.CreateAsyncScope();
    var seeder = seedScope.ServiceProvider.GetRequiredService<IDatabaseSeeder>();
    await seeder.SeedAsync();
}
```

The guard is an explicit `if`-statement — not configuration-driven — so there is no risk of accidentally seeding Production through a misconfigured environment variable.

---

## Recommendations for Future Demo Data Generation

For richer or randomised demo data, consider integrating the [Bogus](https://github.com/bchavez/Bogus) library:

```
dotnet add package Bogus
```

**Why Bogus?**

- Generates locale-aware realistic names, addresses, emails, phone numbers, product names, prices, and dates.
- Supports seeded randomness (`new Faker(seed: 42)`) for reproducible, deterministic test data.
- No changes to the seeder architecture are needed — Bogus replaces the hard-coded static arrays inside each seeder's data-generation logic.

**Suggested approach:**

```csharp
// Inside ProductSeeder.SeedAsync()
var faker = new Faker<Product>()
    .CustomInstantiator(f => new Product(
        f.Commerce.ProductName(),
        f.Commerce.ProductDescription(),
        Sku.Of($"SKU-{f.Random.AlphaNumeric(8).ToUpperInvariant()}"),
        ...));
```

This keeps the seeder architecture intact while scaling to hundreds of realistic records without manual data entry.
