# Specifications

Ardalis.Specification `ISpecification<T>` implementations that encapsulate
query predicates, sorting rules, includes, and paging parameters for repository
queries. Specifications are defined in the Application layer and evaluated
by the Infrastructure (EF Core) implementation.

## How specifications work

```
Application handler
  → builds Specification (filter + sort + page)
  → calls IRepository.ListAsync(spec)
      → Infrastructure evaluates spec against IQueryable
          → SQL is generated
```

## Organisation

```
Specifications/
├── Products/
│   ├── ProductFilterSpec.cs        ← filtered, sorted, paged product list
│   ├── ProductBySkuSpec.cs         ← single product by SKU
│   └── LowStockProductsSpec.cs     ← products where CurrentStock <= MinimumStock
├── Categories/
│   └── ActiveCategoriesSpec.cs
├── Suppliers/
│   └── SupplierFilterSpec.cs
└── AuditLogs/
    └── AuditLogFilterSpec.cs
```

## Naming convention

`{Entity}{Criteria}Spec` — e.g., `ProductFilterSpec`, `LowStockProductsSpec`.

## Benefits of the specification pattern

- Handlers stay thin — query logic does not leak into command handlers.
- Specifications are independently unit-testable without a database.
- EF Core translates them to optimal SQL; handlers never manipulate `IQueryable`.
- The same specification can be reused by multiple handlers.

## What does NOT belong here

- Query handlers → `Features/`
- Pagination models → `Pagination/`
- Domain filter logic → `InventoryManagement.Domain/`
