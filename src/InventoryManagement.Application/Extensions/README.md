# Extensions

Static extension methods that simplify common Application-layer operations
and reduce boilerplate in handlers and validators.

## Planned contents

```
Extensions/
├── ClaimsPrincipalExtensions.cs   ← extract UserId / UserName from ClaimsPrincipal
├── QueryableExtensions.cs         ← IQueryable helpers (ApplyPaging, ApplySort)
├── ResultExtensions.cs            ← map Result<TSource> to Result<TTarget>
└── StringExtensions.cs            ← normalisation helpers (ToCacheKey, ToSlug)
```

## Example — ResultExtensions (planned)

```csharp
public static class ResultExtensions
{
    /// <summary>
    /// Projects the value of a successful Result through a mapping function.
    /// Returns a failure Result unchanged.
    /// </summary>
    public static Result<TOut> Map<TIn, TOut>(
        this Result<TIn> result,
        Func<TIn, TOut> map)
        => result.IsSuccess
            ? Result.Success(map(result.Value!))
            : Result.Failure<TOut>(result.Error!);
}
```

## Rules

- Extension methods must be **pure functions** (no side effects, no I/O).
- Keep each extension class focused on a single type or concern.
- Extension methods on types owned by external packages go here.
- Extension methods on Application-owned types go in the same folder as the type
  (e.g., `Responses/ResultExtensions.cs`).

## What does NOT belong here

- MediatR pipeline behaviours → `Behaviors/`
- Caching helpers → `Caching/`
- Mapping configuration → `Mappings/`
- Domain extension methods → `InventoryManagement.Domain/`
