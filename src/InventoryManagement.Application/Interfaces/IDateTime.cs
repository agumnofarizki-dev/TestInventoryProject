namespace InventoryManagement.Application.Interfaces;

/// <summary>
/// Abstracts date and time access so that command handlers and domain services
/// can be tested deterministically without manipulating system clocks.
///
/// <para>
/// All timestamps produced by the Application layer must be obtained through
/// this interface rather than calling <c>DateTime.UtcNow</c> or
/// <c>DateTimeOffset.UtcNow</c> directly. The production implementation
/// delegates to the system clock; test implementations return a fixed value.
/// </para>
/// </summary>
public interface IDateTime
{
    /// <summary>
    /// The current date and time expressed as UTC.
    /// Equivalent to <c>DateTime.UtcNow</c> in the production implementation.
    /// </summary>
    DateTime UtcNow { get; }

    /// <summary>
    /// The current date and time expressed as a <see cref="DateTimeOffset"/> with
    /// a UTC offset of zero.
    /// Equivalent to <c>DateTimeOffset.UtcNow</c> in the production implementation.
    /// </summary>
    DateTimeOffset UtcNowOffset { get; }

    /// <summary>
    /// The current date in UTC (time component is midnight).
    /// Equivalent to <c>DateTime.UtcNow.Date</c> in the production implementation.
    /// </summary>
    DateTime UtcToday { get; }
}
