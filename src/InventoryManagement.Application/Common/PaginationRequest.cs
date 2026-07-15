namespace InventoryManagement.Application.Common;

/// <summary>
/// Base record for any query that requires server-side pagination.
/// All paginated list queries will inherit from or embed this type.
///
/// Validated by <c>PaginationRequestValidator</c>, which is automatically
/// discovered by FluentValidation's assembly scan on startup and injected
/// into the MediatR pipeline by <c>ValidationBehavior</c>.
/// </summary>
public record PaginationRequest
{
    /// <summary>1-based page index. Must be ≥ 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>Number of items per page. Must be between 1 and 100.</summary>
    public int PageSize { get; init; } = 20;
}
