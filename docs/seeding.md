# Database Seeding Architecture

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
| `SupplierSeeder` | 4 | `IApplicationDbContext` | Creates 5 suppliers |
| `ProductSeeder` | 5 | `IApplicationDbContext` | Creates 20 products across all categories |
| `InventorySeeder` | 6 | `IApplicationDbContext` | Creates ~100 stock transactions over 90 days |

---

## Seeder Execution Order

Order is determined by `ISeeder.Order`. `DatabaseSeeder` sorts by ascending order before executing.

```
1. RoleSeeder      ← no domain dependencies
2. UserSeeder      ← requires roles (Admin must exist)
3. CategorySeeder  ← no domain dependencies
4. SupplierSeeder  ← no domain dependencies
5. ProductSeeder   ← requires categories and suppliers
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

## Seeded Data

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

### Suppliers (5)

Microsoft · Dell Technologies · Logitech · Cisco Systems · HP Inc.

### Products (20)

Distributed across all categories and suppliers. All products start with `CurrentStock = 0`; the `InventorySeeder` builds up stock via domain methods.

| SKU | Name | Category |
|---|---|---|
| ELEC-LAPTOP-001 | Laptop 15" Pro | Electronics |
| ELEC-LAPTOP-002 | Laptop 13" Ultrabook | Electronics |
| ELEC-DESKTOP-001 | Desktop Tower PC | Electronics |
| ELEC-MON-001 | Monitor 27" 4K | Electronics |
| ELEC-KB-001 | Wireless Keyboard | Electronics |
| NET-ROUTER-001 | WiFi 6 Router AX3000 | Networking |
| NET-SWITCH-001 | Managed Switch 24-Port | Networking |
| NET-FW-001 | Next-Gen Firewall Appliance | Networking |
| NET-CABLE-001 | Cat6 Ethernet Cable 10m | Networking |
| NET-AP-001 | Access Point WiFi 6 | Networking |
| ACC-MOUSE-001 | Ergonomic Wireless Mouse | Accessories |
| ACC-USBHUB-001 | USB-C Hub 7-in-1 | Accessories |
| ACC-WEBCAM-001 | HD Webcam 1080p | Accessories |
| ACC-HDMI-001 | HDMI Cable 2m 8K | Accessories |
| ACC-BAG-001 | Laptop Bag 15.6" | Accessories |
| OFF-HEADSET-001 | Office Headset USB | Office Supplies |
| OFF-DOCK-001 | USB-C Docking Station | Office Supplies |
| OFF-PRINT-001 | Inkjet Printer A4 | Office Supplies |
| FURN-DESK-001 | Adjustable Standing Desk | Furniture |
| FURN-CHAIR-001 | Ergonomic Office Chair | Furniture |

### Inventory Transactions (~100 across 90 days)

- **High-movement products** (ELEC-LAPTOP-001, ACC-MOUSE-001, NET-CABLE-001, ACC-HDMI-001): 6–7 transactions each → appear in **Top Moving Products**.
- **Low-stock sentinels** (NET-FW-001, FURN-DESK-001, FURN-CHAIR-001, ELEC-DESKTOP-001): stock driven below `LowStockThreshold` → appear in **Low Stock**.
- **Adjustment example** (ELEC-MON-001): includes a `StockIn` with reference `ADJ-2026-xxx` to simulate a physical inventory audit.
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
