# Product Feature

Reference implementation for the Vertical Slice Architecture used throughout
the Application layer. Every future feature (`Category`, `Supplier`,
`Inventory`, etc.) follows the exact same structure.

---

## Folder layout

```
Features/Product/
├── Commands/
│   ├── CreateProduct/      ← create a new product
│   ├── UpdateProduct/      ← update name, price, category, etc.
│   └── DeleteProduct/      ← soft-delete (sets DeletedAt, raises event)
├── Queries/
│   ├── GetProductById/     ← single product by Guid
│   ├── GetProducts/        ← paged list with optional filters
│   └── SearchProducts/     ← full-text / multi-criteria search
└── Common/
    ├── DTOs/               ← Product-scoped response shapes
    ├── Mappings/           ← AutoMapper profiles for this slice
    └── Specifications/     ← Ardalis.Specification classes for Product queries
```

---

## File naming convention

Every use-case folder (e.g. `CreateProduct/`) contains exactly four files:

| File | Type | Responsibility |
|---|---|---|
| `CreateProductCommand.cs` | `sealed record` implements `ICommand<Guid>` | The input — immutable data bag; no behaviour |
| `CreateProductCommandValidator.cs` | `AbstractValidator<CreateProductCommand>` | FluentValidation rules for the input |
| `CreateProductHandler.cs` | `sealed class` implements `ICommandHandler<CreateProductCommand, Guid>` | Orchestrates the domain call + persistence |
| `CreateProductResponse.cs` | `sealed record` | The value returned inside `Result<T>` on success |

Query folders follow the same pattern (`GetProductByIdQuery`, `GetProductByIdHandler`, `GetProductByIdResponse`).
Queries do not have a validator file unless input constraints are needed.

---

## Contracts used

```csharp
// Command (mutation, returns new entity Id)
public sealed record CreateProductCommand(...) : ICommand<Guid>, IAuthorizedRequest;

// Query (read-only, returns a DTO)
public sealed record GetProductByIdQuery(Guid Id) : IQuery<ProductDto>;
```

- `ICommand<T>` → handler returns `Result<T>` — success carries the value; failure carries an `Error`
- `IQuery<T>`   → handler returns `Result<T>` — same pipeline, read-only
- `IAuthorizedRequest` → opt-in; the `AuthorizationBehavior` rejects unauthenticated callers

---

## Common/DTOs

DTOs here are **Product-scoped** — they are never reused across feature slices.

| DTO | Used by |
|---|---|
| `ProductDto` | `GetProductById`, `GetProducts`, `SearchProducts` |
| `ProductSummaryDto` | Paged list responses (lighter payload than `ProductDto`) |

DTOs implement `IMapFrom<Product>` to opt into the assembly-scan AutoMapper convention:
```csharp
public sealed record ProductDto : IMapFrom<Product>
{
    // AutoMapper maps matching property names automatically.
    // Override Mapping(Profile p) only when custom mapping is required.
}
```

---

## Common/Mappings

AutoMapper profiles that are too complex for the `IMapFrom<T>` convention.
Prefer co-locating mapping logic on the DTO via `IMapFrom<T>.Mapping(Profile p)` —
only create a dedicated profile here when mapping spans multiple source types or
requires value resolvers.

---

## Common/Specifications

[Ardalis.Specification](https://specification.ardalis.com/) classes that
encapsulate EF Core query logic for Product.

Naming: `ProductByIdSpec`, `ProductsByFilterSpec`, `ActiveProductsSpec`.

Handlers inject the specification into the repository — no raw LINQ leaks into
the handler body.

---

## Adding a new Product use-case

1. Create a subfolder under `Commands/` or `Queries/`.
2. Add the four files (Command/Query, Validator, Handler, Response).
3. The `ValidationBehavior` discovers the validator automatically.
4. The `MappingProfile` discovers any new `IMapFrom<T>` DTOs automatically.
5. No changes to `DependencyInjection.cs` are needed.
