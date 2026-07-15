namespace InventoryManagement.Application.Common;

/// <summary>
/// Categorises an <see cref="Error"/> by its HTTP semantic so the API layer's
/// exception-handling middleware can map a failed <see cref="Result"/> to the
/// correct HTTP status code without switching on error message strings.
/// </summary>
public enum ErrorType
{
    /// <summary>
    /// Sentinel value — used only in <see cref="Error.None"/> to indicate the
    /// absence of an error in a successful result. Never appears in a failure.
    /// </summary>
    None = 0,

    /// <summary>
    /// General domain or application failure not covered by a more specific type.
    /// Maps to HTTP 500 Internal Server Error when unhandled, or 400 Bad Request
    /// when surfaced explicitly.
    /// </summary>
    Failure = 1,

    /// <summary>
    /// One or more input validation rules failed.
    /// Maps to HTTP 422 Unprocessable Entity with a field-keyed error body.
    /// </summary>
    Validation = 2,

    /// <summary>
    /// The requested resource does not exist.
    /// Maps to HTTP 404 Not Found.
    /// </summary>
    NotFound = 3,

    /// <summary>
    /// The operation conflicts with current state
    /// (e.g., duplicate SKU, duplicate email, stale version).
    /// Maps to HTTP 409 Conflict.
    /// </summary>
    Conflict = 4,

    /// <summary>
    /// The authenticated user lacks permission to perform this operation.
    /// Maps to HTTP 403 Forbidden.
    /// </summary>
    Forbidden = 5,

    /// <summary>
    /// The operation requires an authenticated user but none is present.
    /// Maps to HTTP 401 Unauthorized.
    /// </summary>
    Unauthorized = 6
}
