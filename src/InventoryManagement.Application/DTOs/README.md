# DTOs

Data Transfer Objects used to move data between the Application and API layers.
DTOs are the **public API surface** of the Application layer — they decouple the
domain model from the HTTP contract.

## Organisation

DTOs are grouped by domain concept, mirroring the `Features/` structure:

```
DTOs/
├── Auth/
│   ├── LoginDto.cs
│   ├── TokenDto.cs
│   └── RefreshTokenDto.cs
├── Users/
│   ├── UserDto.cs
│   ├── CreateUserDto.cs
│   └── UpdateUserDto.cs
├── Products/
│   ├── ProductDto.cs
│   ├── ProductSummaryDto.cs
│   ├── CreateProductDto.cs
│   └── UpdateProductDto.cs
├── Categories/
├── Suppliers/
└── Inventory/
```

## Naming conventions

| Purpose | Suffix | Example |
|---------|--------|---------|
| Read response | `Dto` | `ProductDto` |
| Create request body | `CreateDto` | `CreateProductDto` |
| Update request body | `UpdateDto` | `UpdateProductDto` |
| Compact list item | `SummaryDto` | `ProductSummaryDto` |

## Rules

- DTOs are `sealed record` types with `init`-only properties.
- DTOs implement `IMapFrom<TEntity>` (from `Mappings/`) to self-describe their
  AutoMapper configuration.
- DTOs do **not** contain business logic, validation, or database annotations.
- Validation lives in `Validators/`, not on DTOs.

## What does NOT belong here

- Domain entities → `InventoryManagement.Domain/Entities/`
- External API contracts (Swagger schemas) → generated from DTOs automatically
- Command/query payloads → inline in `Features/` command/query records
