# Responses

Shared response wrapper types returned from Application handlers to the API layer.

## Current types

| Type | Purpose |
|------|---------|
| `Result` | Void command outcome — success or named failure without exception |
| `Result<T>` | Valued command/query outcome — carries a payload on success |

## Design principle

`Result` and `Result<T>` are used for **expected, recoverable business outcomes**
where throwing an exception would be semantically wrong:

- The operation "did not find the product" is not exceptional — it is a valid path.
- The operation "selling price is lower than purchase price" is a business rule
  violation caught at the domain level.

For **unexpected failures** (database down, programming error), exceptions
propagate normally and the API's global error handler returns HTTP 500.

## Usage contract

```
Handler returns Result.Success()           → API returns 200/201/204
Handler returns Result.Failure("reason")   → API returns 400/422 with ProblemDetails
Handler throws NotFoundException           → API returns 404
Handler throws ForbiddenException          → API returns 403
```

## Planned additions

| Type | Purpose |
|------|---------|
| `PaginatedResponse<T>` | Wraps `PagedResult<T>` from Domain for API serialisation |

## What does NOT belong here

- Pagination domain types → `InventoryManagement.Domain/Common/PagedResult.cs`
- Pagination request parameters → `Pagination/`
- Exception types → `Exceptions/`
