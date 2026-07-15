using FluentValidation.Results;

namespace InventoryManagement.Application.Common;

/// <summary>
/// A specialisation of <see cref="Error"/> that carries one or more
/// field-level validation failures produced by the Application layer.
///
/// <para>
/// <see cref="ValidationError"/> is returned in a failed <see cref="Result"/> when
/// the domain rejects input for business-rule reasons (e.g., a stock quantity would
/// go negative). Infrastructure-level FluentValidation failures are handled
/// separately by <see cref="Behaviors.ValidationBehavior{TRequest,TResponse}"/>,
/// which throws an <see cref="Exceptions.ValidationException"/>.
/// </para>
///
/// <para>
/// Usage in a command handler:
/// <code>
///     if (quantity &lt; 0)
///         return ValidationError.From([new("Quantity", "Quantity.Negative", "Quantity must be positive.")]);
/// </code>
/// </para>
/// </summary>
public sealed record ValidationError : Error
{
    // ── Nested type ───────────────────────────────────────────────────────────

    /// <summary>A single field-level validation failure.</summary>
    /// <param name="PropertyName">The name of the property that failed validation.</param>
    /// <param name="ErrorCode">Machine-readable code (e.g., "NotEmptyValidator").</param>
    /// <param name="ErrorMessage">Human-readable explanation.</param>
    public sealed record FieldError(
        string PropertyName,
        string ErrorCode,
        string ErrorMessage);

    // ── Constructor ───────────────────────────────────────────────────────────

    private ValidationError(IReadOnlyList<FieldError> errors)
        : base(
            code: "Validation.Failed",
            description: "One or more validation failures occurred.",
            type: ErrorType.Validation)
    {
        Errors = errors;
    }

    // ── Properties ────────────────────────────────────────────────────────────

    /// <summary>The individual field-level failures that caused this error.</summary>
    public IReadOnlyList<FieldError> Errors { get; }

    // ── Factories ─────────────────────────────────────────────────────────────

    /// <summary>Creates a <see cref="ValidationError"/> from a sequence of field errors.</summary>
    public static ValidationError From(IEnumerable<FieldError> errors) =>
        new([.. errors]);

    /// <summary>
    /// Creates a <see cref="ValidationError"/> directly from FluentValidation
    /// <see cref="ValidationFailure"/> instances so that validation behaviours
    /// and specification validators can produce typed results without manual mapping.
    /// </summary>
    public static ValidationError From(IEnumerable<ValidationFailure> failures) =>
        From(failures.Select(f =>
            new FieldError(f.PropertyName, f.ErrorCode ?? string.Empty, f.ErrorMessage)));

    // ── Implicit conversion ───────────────────────────────────────────────────

    /// <summary>
    /// Returns <see cref="Result.Failure(Error)"/> so that a <see cref="ValidationError"/>
    /// can be returned directly where a <see cref="Result"/> is expected.
    /// </summary>
    public static implicit operator Result(ValidationError error) => Result.Failure(error);
}
