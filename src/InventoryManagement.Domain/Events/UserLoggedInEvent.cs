namespace InventoryManagement.Domain.Events;

public sealed record UserLoggedInEvent(
    Guid UserId,
    string Email,
    string? IpAddress) : DomainEvent;
