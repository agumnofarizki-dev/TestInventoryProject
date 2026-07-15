using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.ValueObjects;

/// <summary>
/// Multi-line postal address for suppliers.
/// Street is required; City, State, PostalCode, and Country are optional
/// to accommodate international address formats that do not always map
/// cleanly onto Western postal schemas.
/// </summary>
public sealed record Address
{
    public string Street { get; }
    public string? City { get; }
    public string? State { get; }
    public string? PostalCode { get; }
    public string? Country { get; }

    private Address(string street, string? city, string? state, string? postalCode, string? country)
    {
        Street = street;
        City = city;
        State = state;
        PostalCode = postalCode;
        Country = country;
    }

    public static Address Of(
        string street,
        string? city = null,
        string? state = null,
        string? postalCode = null,
        string? country = null)
    {
        if (string.IsNullOrWhiteSpace(street))
            throw new DomainException("Street cannot be empty.");

        if (street.Length > 200)
            throw new DomainException("Street cannot exceed 200 characters.");

        return new Address(
            street.Trim(),
            city?.Trim(),
            state?.Trim(),
            postalCode?.Trim(),
            country?.Trim());
    }

    public override string ToString()
    {
        var parts = new[] { Street, City, State, PostalCode, Country }
            .Where(p => !string.IsNullOrWhiteSpace(p));
        return string.Join(", ", parts);
    }
}
