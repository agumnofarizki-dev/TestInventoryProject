namespace InventoryManagement.Domain.Events;

public sealed record UserLoggedOutEvent(
    Guid UserId,
    string Email) : DomainEvent;
