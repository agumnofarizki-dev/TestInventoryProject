namespace InventoryManagement.Application.Exceptions;

/// <summary>
/// Thrown when a requested resource cannot be found.
/// The API layer maps this to HTTP 404 Not Found (RFC 7807 ProblemDetails).
/// </summary>
public sealed class NotFoundException : ApplicationException
{
    public NotFoundException(string resourceName, object key)
        : base($"{resourceName} with key '{key}' was not found.") 
    {
        ResourceName = resourceName;
        Key = key;
    }

    /// <summary>The entity type that was not found (e.g., "Product", "Category").</summary>
    public string ResourceName { get; }

    /// <summary>The identifier that was looked up.</summary>
    public object Key { get; }
}
