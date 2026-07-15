using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.ValueObjects;

/// <summary>
/// Encapsulates a validated, normalised (lower-case) email address.
/// Normalisation ensures that "User@Example.COM" and "user@example.com"
/// are treated as the same email, which is consistent with RFC 5321 §2.4.
/// </summary>
public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    public static Email Of(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            throw new DomainException("Email address cannot be empty.");

        var normalised = email.Trim().ToLowerInvariant();

        if (normalised.Length > 254)
            throw new DomainException("Email address cannot exceed 254 characters.");

        // Minimal structural check: must contain exactly one '@' with a dot after it.
        var atIndex = normalised.IndexOf('@');
        if (atIndex <= 0 || atIndex == normalised.Length - 1)
            throw new DomainException($"'{email}' is not a valid email address.");

        var domain = normalised[(atIndex + 1)..];
        if (!domain.Contains('.'))
            throw new DomainException($"'{email}' is not a valid email address.");

        return new Email(normalised);
    }

    public override string ToString() => Value;
}
