namespace InventoryManagement.Domain.Interfaces.Services;

/// <summary>
/// Abstracts the system clock so that all date/time values are consistent
/// across a single request and are easily overridable in unit tests.
///
/// All timestamps in the system are UTC. Never use DateTime.Now or
/// DateTime.UtcNow directly inside domain or application logic — always
/// inject this service.
/// </summary>
public interface IDateTimeService
{
    DateTime UtcNow { get; }
}
