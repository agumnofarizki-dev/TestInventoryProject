namespace InventoryManagement.Domain.Exceptions;

/// <summary>
/// Thrown when an operation violates a business rule that cannot be expressed
/// as a simple validation check — e.g., attempting to delete a category that
/// still has active products.
///
/// Unlike NotFoundException or ConflictException, this represents a rule
/// embedded in the business domain rather than a resource lifecycle issue.
/// </summary>
public class BusinessRuleException : DomainException
{
    public BusinessRuleException(string message) : base(message) { }

    public BusinessRuleException(string ruleName, string message)
        : base($"[{ruleName}] {message}") { }
}
