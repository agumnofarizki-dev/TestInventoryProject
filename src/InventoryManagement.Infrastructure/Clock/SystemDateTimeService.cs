using InventoryManagement.Application.Interfaces;

namespace InventoryManagement.Infrastructure.Clock;

/// <summary>
/// Production implementation of <see cref="IDateTime"/>.
/// Delegates every property to the system clock so that all timestamps
/// produced by command handlers are expressed in UTC and can be tested
/// deterministically by substituting this class with a fixed-clock stub.
/// </summary>
/// <remarks>
/// Registered as <b>Singleton</b> — the class is stateless and has no
/// mutable fields, so a single instance shared across all requests is safe.
/// </remarks>
internal sealed class SystemDateTimeService : IDateTime
{
    /// <inheritdoc />
    public DateTime UtcNow => DateTime.UtcNow;

    /// <inheritdoc />
    public DateTimeOffset UtcNowOffset => DateTimeOffset.UtcNow;

    /// <inheritdoc />
    public DateTime UtcToday => DateTime.UtcNow.Date;
}
