namespace InventoryManagement.Application.Exceptions;

/// <summary>
/// Thrown when an operation requires an authenticated user but no valid
/// identity is present in the current request context.
/// The API layer maps this to HTTP 401 Unauthorized (RFC 7807 ProblemDetails).
///
/// <para>
/// Distinct from <see cref="ForbiddenException"/> (HTTP 403) — here the user is
/// simply unknown or unauthenticated, not a known user who lacks permission.
/// </para>
/// </summary>
public sealed class UnauthorizedException : ApplicationException
{
    public UnauthorizedException()
        : base("Authentication is required to perform this action.") { }

    public UnauthorizedException(string message)
        : base(message) { }
}
