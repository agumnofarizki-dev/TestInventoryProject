using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.ValueObjects;

/// <summary>
/// Stock Keeping Unit — the primary product identifier.
/// Normalised to upper-case so "abc-001" and "ABC-001" refer to the same product.
/// Immutable after product creation: once a SKU is assigned, it cannot change
/// (changing it would invalidate historical transaction records).
/// </summary>
public sealed record Sku
{
    public const int MaxLength = 50;

    public string Value { get; }

    private Sku(string value) => Value = value;

    public static Sku Of(string sku)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new DomainException("SKU cannot be empty.");

        var normalised = sku.Trim().ToUpperInvariant();

        if (normalised.Length > MaxLength)
            throw new DomainException($"SKU cannot exceed {MaxLength} characters.");

        return new Sku(normalised);
    }

    public override string ToString() => Value;
}
