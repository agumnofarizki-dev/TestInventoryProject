# Features

The CQRS core of the Application layer. Each feature module corresponds to one
domain aggregate or bounded sub-context and contains all Commands, Queries, and
their handlers.

## Folder structure

```
Features/
├── Auth/
│   ├── Commands/
│   │   ├── Login/
│   │   │   ├── LoginCommand.cs
│   │   │   └── LoginCommandHandler.cs
│   │   ├── Logout/
│   │   └── RefreshToken/
│   └── Queries/
├── Users/
│   ├── Commands/
│   │   ├── CreateUser/
│   │   ├── UpdateUser/
│   │   ├── DeactivateUser/
│   │   └── ChangePassword/
│   └── Queries/
│       ├── GetUsers/
│       └── GetUserById/
├── Products/
│   ├── Commands/
│   │   ├── CreateProduct/
│   │   ├── UpdateProduct/
│   │   ├── DeleteProduct/
│   │   ├── StockIn/
│   │   └── StockOut/
│   └── Queries/
│       ├── GetProducts/
│       ├── GetProductById/
│       └── GetLowStockProducts/
├── Categories/
├── Suppliers/
├── InventoryTransactions/
└── AuditLogs/
```

## Command structure (per use case)

Each leaf folder contains exactly these files:

```
CreateProduct/
├── CreateProductCommand.cs       ← ICommand<Result<ProductDto>> record
└── CreateProductCommandHandler.cs ← IRequestHandler<CreateProductCommand, Result<ProductDto>>
```

Validators live in `Validators/` (mirroring this structure) or co-located in
the same folder — team convention decides, but must be consistent.

## Naming conventions (from `architecture.md`)

| Concept | Pattern | Example |
|---------|---------|---------|
| Command | `{Action}{Entity}Command` | `CreateProductCommand` |
| Handler | `{Action}{Entity}CommandHandler` | `CreateProductCommandHandler` |
| Query | `Get{Entity}Query` | `GetProductsQuery` |
| Query handler | `Get{Entity}QueryHandler` | `GetProductsQueryHandler` |

## Rules

- One command/query per file.
- One handler per file.
- Handlers inject only interfaces from `Domain/Interfaces/` and
  `Application/Interfaces/` — never Infrastructure concrete types.
- Handlers call aggregate methods, then `IUnitOfWork.SaveChangesAsync`.
- Handlers do **not** raise domain events directly — entities raise them,
  Infrastructure dispatches them after `SaveChanges`.

## What does NOT belong here

- Domain logic → `InventoryManagement.Domain/`
- DTOs → `DTOs/`
- Validators → `Validators/`
- Specifications → `Specifications/`
