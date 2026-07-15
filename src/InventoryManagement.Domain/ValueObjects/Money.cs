using InventoryManagement.Domain.Exceptions;

namespace InventoryManagement.Domain.ValueObjects;

/// <summary>
/// Represents a non-negative monetary amount rounded to 2 decimal places.
///
/// Why sealed record:
///   - Structural equality (two Money(10.00) are equal) — correct for value objects.
///   - Immutable by design; creating a new price always returns a new instance.
///
/// Amounts are always rounded with MidpointRounding.AwayFromZero (banker's
/// rounding would silently distort prices at boundaries like 0.005).
/// </summary>
public sealed record Money
{
    public decimal Amount { get; }

    private Money(decimal amount) => Amount = amount;

    public static Money Of(decimal amount)
    {
        if (amount < 0)
            throw new DomainException("Money amount cannot be negative.");

        var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        return new Money(rounded);
    }

    public static Money Zero => new(0m);

    // ── Arithmetic ──────────────────────────────────────────────────────────────

    public static Money operator +(Money a, Money b) => new(a.Amount + b.Amount);
    public static Money operator -(Money a, Money b)
    {
        var result = a.Amount - b.Amount;
        if (result < 0)
            throw new DomainException("Money subtraction would produce a negative amount.");
        return new Money(result);
    }
    public static Money operator *(Money a, decimal multiplier) => Money.Of(a.Amount * multiplier);

    // ── Comparison ───────────────────────────────────────────────────────────────
    public static bool operator >(Money a, Money b) => a.Amount > b.Amount;
    public static bool operator <(Money a, Money b) => a.Amount < b.Amount;
    public static bool operator >=(Money a, Money b) => a.Amount >= b.Amount;
    public static bool operator <=(Money a, Money b) => a.Amount <= b.Amount;

    public override string ToString() => Amount.ToString("F2");
}
