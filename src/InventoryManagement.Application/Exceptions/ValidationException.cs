using FluentValidation.Results;

namespace InventoryManagement.Application.Exceptions;

/// <summary>
/// Thrown by <see cref="Behaviors.ValidationBehavior{TRequest,TResponse}"/>
/// when one or more FluentValidation validators report failures.
/// The API layer maps this to HTTP 422 Unprocessable Entity (RFC 7807
/// ProblemDetails) with the full list of field errors in the response body.
/// </summary>
public sealed class ValidationException : ApplicationException
{
    public ValidationException(IEnumerable<ValidationFailure> failures)
        : base("One or more validation failures occurred.") 
    {
        Errors = failures
            .GroupBy(f => f.PropertyName, f => f.ErrorMessage)
            .ToDictionary(g => g.Key, g => g.ToArray());
    }

    /// <summary>
    /// Field-keyed dictionary of error messages.
    /// Key: the property name (e.g., <c>"Name"</c>, <c>"Email"</c>).
    /// Value: one or more error messages for that property.
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
