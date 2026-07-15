namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Thrown when an operation would create a duplicate of a uniqueness-constrained
/// resource — e.g., duplicate SKU, duplicate category name, duplicate email.
/// The API layer maps this to HTTP 409 Conflict.
/// </summary>
public sealed class ConflictException : DomainException
{
    public ConflictException(string entityName, string fieldName, string value)
        : base($"{entityName} with {fieldName} '{value}' already exists.") { }

    public ConflictException(string message)
        : base(message) { }
}
