namespace InventoryManagement.Application.Common;

/// <summary>
/// A structured, immutable description of an operation failure.
/// Used as the failure payload in <see cref="Result"/> and <see cref="Result{T}"/>.
///
/// <para>
/// An Error carries three pieces of information:
/// <list type="bullet">
///   <item><term>Code</term><description>Machine-readable identifier.
///   Convention: "{Entity}.{Issue}", e.g. "Product.NotFound".</description></item>
///   <item><term>Description</term><description>Human-readable explanation.
///   Suitable for logging; may be surfaced to clients.</description></item>
///   <item><term>Type</term><description>Semantic category used by the API layer
///   to select the HTTP status code.</description></item>
/// </list>
/// </para>
///
/// <para>
/// Static factory methods provide a type-safe, self-documenting way to create errors:
/// <code>
///     Error.NotFound("Product.NotFound", $"Product '{id}' was not found.");
///     Error.Conflict("Category.DuplicateName", $"A category named '{name}' already exists.");
/// </code>
/// </para>
///
/// <para>
/// An implicit conversion operator allows handlers to return an Error directly
/// wherever a <see cref="Result"/> is expected:
/// <code>
///     return Error.NotFound("Product.NotFound", $"Product '{id}' was not found.");
/// </code>
/// </para>
/// </summary>
public record Error
{
    // ── Sentinel ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Represents the absence of an error.
    /// Stored in <see cref="Result.Error"/> for every successful result.
    /// Must never appear in a failure result.
    /// </summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);

    // ── Constructor ───────────────────────────────────────────────────────────

    protected Error(string code, string description, ErrorType type)
    {
        Code = code;
        Description = description;
        Type = type;
    }

    // ── Properties ────────────────────────────────────────────────────────────

    /// <summary>
    /// Machine-readable error identifier. Convention: "{Entity}.{Issue}".
    /// Examples: "Product.NotFound", "Category.DuplicateName", "Auth.InvalidCredentials".
    /// </summary>
    public string Code { get; }

    /// <summary>
    /// Human-readable description of the failure.
    /// Suitable for logging and may be shown to the end user.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Semantic category used by the API layer to choose the HTTP status code
    /// without switching on error message strings.
    /// </summary>
    public ErrorType Type { get; }

    // ── Static factories ─────────────────────────────────────────────────────

    /// <summary>General domain or application failure (HTTP 400 / 500).</summary>
    public static Error Failure(string code, string description) =>
        new(code, description, ErrorType.Failure);

    /// <summary>
    /// Input validation failure (HTTP 422).
    /// Prefer <see cref="ValidationError.From"/> when multiple field-level
    /// failures need to be captured.
    /// </summary>
    public static Error Validation(string code, string description) =>
        new(code, description, ErrorType.Validation);

    /// <summary>The requested resource was not found (HTTP 404).</summary>
    public static Error NotFound(string code, string description) =>
        new(code, description, ErrorType.NotFound);

    /// <summary>
    /// The operation conflicts with existing state —
    /// duplicate SKU, duplicate email, stale version, etc. (HTTP 409).
    /// </summary>
    public static Error Conflict(string code, string description) =>
        new(code, description, ErrorType.Conflict);

    /// <summary>
    /// The authenticated user lacks permission for this operation (HTTP 403).
    /// </summary>
    public static Error Forbidden(string code, string description) =>
        new(code, description, ErrorType.Forbidden);

    /// <summary>
    /// The operation requires an authenticated user but none is present (HTTP 401).
    /// </summary>
    public static Error Unauthorized(string code, string description) =>
        new(code, description, ErrorType.Unauthorized);

    // ── Implicit conversion ───────────────────────────────────────────────────

    /// <summary>
    /// Wraps this error in a failed <see cref="Result"/> so it can be returned
    /// directly from handlers typed to return <see cref="Result"/>.
    /// </summary>
    public static implicit operator Result(Error error) => Result.Failure(error);
}
