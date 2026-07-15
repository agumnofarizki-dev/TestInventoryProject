namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Thrown when an entity that must exist cannot be found.
/// The API layer maps this to HTTP 404 Not Found.
/// </summary>
public sealed class NotFoundException : DomainException
{
    public NotFoundException(string entityName, Guid id)
        : base($"{entityName} with ID '{id}' was not found.") { }

    public NotFoundException(string message)
        : base(message) { }
}
