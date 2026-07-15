using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.ValueObjects;

/// <summary>
/// Phone number stored and validated in E.164 format (+[country][number]).
/// E.164 is the international standard that ensures interoperability with
/// SMS gateways and telephony APIs without country-specific logic.
/// </summary>
public sealed record PhoneNumber
{
    public const int MaxLength = 20;

    public string Value { get; }

    private PhoneNumber(string value) => Value = value;

    public static PhoneNumber Of(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException("Phone number cannot be empty.");

        var trimmed = phone.Trim();

        if (trimmed.Length > MaxLength)
            throw new DomainException($"Phone number cannot exceed {MaxLength} characters.");

        if (!trimmed.StartsWith('+'))
            throw new DomainException("Phone number must be in E.164 format (e.g. +628123456789).");

        // After '+', only digits are allowed.
        if (!trimmed[1..].All(char.IsDigit))
            throw new DomainException("Phone number must contain only digits after the leading '+'.");

        if (trimmed.Length < 8 || trimmed.Length > MaxLength)
            throw new DomainException("Phone number must be between 8 and 20 characters.");

        return new PhoneNumber(trimmed);
    }

    public override string ToString() => Value;
}
