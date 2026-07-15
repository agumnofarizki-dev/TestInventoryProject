# Exceptions

Application-layer exception types that represent **expected, named failure states**.
Each type maps 1-to-1 to an HTTP status code via the API layer's
`ExceptionHandlingMiddleware`.

## Mapping to HTTP status codes

| Exception | HTTP | When to throw |
|-----------|------|---------------|
| `NotFoundException` | 404 | Entity not found by ID or unique key |
| `ValidationException` | 422 | One or more FluentValidation rule failures |
| `ForbiddenException` | 403 | Authenticated user lacks permission for this resource |
| `ConflictException` | 409 | Uniqueness constraint violated (duplicate SKU, email, etc.) |

## Design principle

These are **not** domain exceptions (`DomainException` lives in Domain).
They are application-layer concerns: the result of an Application handler
detecting a state that prevents completing the use case.

Do **not** use these exceptions for unexpected infrastructure failures
(database down, network timeout). Those propagate as unhandled exceptions
and are caught by the global error handler, which returns HTTP 500.

## What does NOT belong here

- `DomainException` → `InventoryManagement.Domain/Exceptions/`
- Infrastructure exceptions (EF Core, Redis) → Infrastructure handles them
