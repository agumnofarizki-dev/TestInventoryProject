# Pagination

Shared pagination request and response models used by all list queries in
the Application layer.

## Planned contents

```
Pagination/
├── PaginationRequest.cs        ← base record for paginated query input
└── PaginatedResponse.cs        ← wraps Domain's PagedResult<T> for API output
```

## PaginationRequest (planned)

```csharp
/// <summary>
/// Base record for all paginated list queries.
/// Inherited by query records that add filter/sort parameters.
/// </summary>
public record PaginationRequest
{
    private const int MaxPageSize = 100;

    public int Page { get; init; } = 1;

    private int _pageSize = 20;
    public int PageSize
    {
        get => _pageSize;
        init => _pageSize = value > MaxPageSize ? MaxPageSize : value;
    }
}
```

## PaginatedResponse (planned)

```csharp
/// <summary>
/// API-facing wrapper for Domain's PagedResult&lt;T&gt;.
/// Exposes the metadata the UI needs to render a pagination control.
/// </summary>
public sealed record PaginatedResponse<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages { get; init; }
    public bool HasPreviousPage { get; init; }
    public bool HasNextPage { get; init; }
}
```

## Relationship with Domain's PagedResult

`PagedResult<T>` (in `Domain/Common/`) carries domain entities or raw data
from repositories. `PaginatedResponse<T>` carries DTOs after mapping, and
is what the API layer serializes to JSON.

The translation happens in query handlers:
```csharp
var pagedDtos = mapper.Map<IReadOnlyList<ProductDto>>(pagedResult.Items);
return new PaginatedResponse<ProductDto> { Items = pagedDtos, ... };
```

## What does NOT belong here

- `PagedResult<T>` (domain primitive) → `InventoryManagement.Domain/Common/`
- Sorting/filtering parameters → query-specific properties on each query record
