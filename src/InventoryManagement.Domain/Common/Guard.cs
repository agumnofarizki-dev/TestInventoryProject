using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.Common;

/// <summary>
/// Internal guard-clause helper. Centralises precondition checks used by
/// entity constructors and mutation methods, keeping the aggregate root code
/// readable and the error messages consistent.
///
/// internal scope: only usable within InventoryManagement.Domain — the domain
/// should be the single place where these rules live.
/// </summary>
internal static class Guard
{
    internal static void AgainstNullOrWhiteSpace(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"'{parameterName}' cannot be null or empty.");
    }

    internal static void AgainstNull<T>(T? value, string parameterName) where T : class
    {
        if (value is null)
            throw new DomainException($"'{parameterName}' cannot be null.");
    }

    internal static void AgainstNonPositive(int value, string parameterName)
    {
        if (value <= 0)
            throw new DomainException($"'{parameterName}' must be greater than zero.");
    }

    internal static void AgainstNonPositive(decimal value, string parameterName)
    {
        if (value <= 0)
            throw new DomainException($"'{parameterName}' must be greater than zero.");
    }

    internal static void AgainstNegative(int value, string parameterName)
    {
        if (value < 0)
            throw new DomainException($"'{parameterName}' cannot be negative.");
    }

    internal static void AgainstNegative(decimal value, string parameterName)
    {
        if (value < 0)
            throw new DomainException($"'{parameterName}' cannot be negative.");
    }

    internal static void AgainstExceedsLength(string? value, int maxLength, string parameterName)
    {
        if (value is not null && value.Length > maxLength)
            throw new DomainException($"'{parameterName}' cannot exceed {maxLength} characters.");
    }
}
