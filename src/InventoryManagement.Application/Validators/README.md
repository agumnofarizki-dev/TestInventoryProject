# Validators

FluentValidation `AbstractValidator<T>` implementations for every Command and Query
that requires input validation.

## Organisation

Validators mirror the `Features/` folder structure exactly:

```
Validators/
├── Auth/
│   ├── LoginCommandValidator.cs
│   └── RefreshTokenCommandValidator.cs
├── Users/
│   ├── CreateUserCommandValidator.cs
│   └── UpdateUserCommandValidator.cs
├── Products/
│   ├── CreateProductCommandValidator.cs
│   ├── UpdateProductCommandValidator.cs
│   ├── StockInCommandValidator.cs
│   └── StockOutCommandValidator.cs
├── Categories/
└── Suppliers/
```

## How validation works

1. `DependencyInjection.AddApplication()` calls
   `services.AddValidatorsFromAssembly(assembly)`, which registers every
   `AbstractValidator<T>` as `IValidator<T>`.
2. `ValidationBehavior<TRequest, TResponse>` (in `Behaviors/`) resolves all
   `IValidator<TRequest>` instances and runs them before the handler executes.
3. If any rule fails, `ValidationException` is thrown with a field-keyed
   error dictionary.
4. The API layer's `ExceptionHandlingMiddleware` maps `ValidationException` to
   HTTP 422 Unprocessable Entity with RFC 7807 ProblemDetails.

## Rules

- Each validator is `sealed` and inherits `AbstractValidator<TCommand>`.
- Validators enforce **syntactic** correctness (non-empty, max length, format).
- Cross-entity uniqueness checks (e.g., "is this SKU already used?") belong in
  the **validator** — they call an `IRepository` method injected via constructor.
- Validators never mutate state or raise events.

## Naming convention

`{Command}Validator` — e.g., `CreateProductCommandValidator`.

## What does NOT belong here

- Domain invariants (negative stock, price ordering) → enforced inside entities
- Authorization checks → `Authorization/`
- Business rules that span aggregates → Application handler guard clauses
