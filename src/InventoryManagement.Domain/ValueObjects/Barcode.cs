using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.ValueObjects;

/// <summary>
/// Optional product barcode (EAN-13, UPC-A, QR, etc.).
/// Unlike SKU, a barcode can be updated — it is an external identifier that
/// may be corrected or supplemented over the product's lifetime.
/// </summary>
public sealed record Barcode
{
    public const int MaxLength = 100;

    public string Value { get; }

    private Barcode(string value) => Value = value;

    public static Barcode Of(string barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
            throw new DomainException("Barcode cannot be empty.");

        var trimmed = barcode.Trim();

        if (trimmed.Length > MaxLength)
            throw new DomainException($"Barcode cannot exceed {MaxLength} characters.");

        return new Barcode(trimmed);
    }

    public override string ToString() => Value;
}
