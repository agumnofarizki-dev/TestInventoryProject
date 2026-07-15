namespace InventoryManagement.Application.Exceptions;

/// <summary>
/// Thrown when a create or update operation would violate a uniqueness constraint
/// (e.g., duplicate SKU, duplicate email, duplicate category name).
/// The API layer maps this to HTTP 409 Conflict (RFC 7807 ProblemDetails).
///
/// Using a dedicated exception type — rather than returning a bool — keeps
/// command handlers clean: they throw and the caller handles it in one place
/// (the exception middleware), rather than checking return values at every call site.
/// </summary>
public sealed class ConflictException : ApplicationException
{
    public ConflictException(string resourceName, string fieldName, object value)
        : base($"{resourceName} with {fieldName} '{value}' already exists.")
    {
        ResourceName = resourceName;
        FieldName = fieldName;
        Value = value;
    }

    public string ResourceName { get; }
    public string FieldName { get; }
    public object Value { get; }
}
