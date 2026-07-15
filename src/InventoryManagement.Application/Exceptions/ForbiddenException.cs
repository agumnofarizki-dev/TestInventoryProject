namespace InventoryManagement.Application.Exceptions;

/// <summary>
/// Thrown when an authenticated user attempts an operation they are not
/// permitted to perform (role or ownership check failure).
/// The API layer maps this to HTTP 403 Forbidden (RFC 7807 ProblemDetails).
///
/// Distinct from an authentication failure (401) — the user IS known but
/// does not have the required permission for this specific operation.
/// </summary>
public sealed class ForbiddenException : ApplicationException
{
    public ForbiddenException()
        : base("You do not have permission to perform this action.") { }

    public ForbiddenException(string message) : base(message) { }
}
