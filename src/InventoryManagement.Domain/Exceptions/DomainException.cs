namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Root of the domain exception hierarchy.
/// Thrown when an invariant inside the domain model is violated — i.e., when
/// the system has been asked to reach an invalid state. These are programmer/
/// integration errors, not user-facing validation failures.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }

    public DomainException(string message, Exception innerException)
        : base(message, innerException) { }
}
