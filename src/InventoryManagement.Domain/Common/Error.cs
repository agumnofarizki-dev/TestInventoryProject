namespace InventoryManagement.Domain.Common;

/// <summary>
/// Strongly-typed, immutable error descriptor used by the Result pattern.
/// Records are used here for structural equality — two Error instances with
/// the same Code and Message are considered equal in tests and comparisons.
/// </summary>
/// <param name="Code">Machine-readable identifier, e.g. "Product.NotFound".</param>
/// <param name="Message">Human-readable explanation shown to the caller.</param>
public sealed record Error(string Code, string Message)
{
    /// <summary>Represents the absence of an error (success state).</summary>
    public static readonly Error None = new(string.Empty, string.Empty);

    /// <summary>Generic null-reference error for guard-clause failures.</summary>
    public static readonly Error NullValue = new("General.NullValue", "A null value was provided.");
}
