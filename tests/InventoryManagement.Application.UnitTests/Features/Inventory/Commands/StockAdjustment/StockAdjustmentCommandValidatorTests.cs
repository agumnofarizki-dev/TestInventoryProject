using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Inventory.StockAdjustment;

namespace InventoryManagement.Application.UnitTests.Features.Inventory.Commands.StockAdjustment;

/// <summary>Unit tests for <see cref="StockAdjustmentValidator"/>.</summary>
public sealed class StockAdjustmentCommandValidatorTests
{
    private readonly StockAdjustmentValidator _validator = new();

    private static StockAdjustmentCommand ValidCommand() =>
        new(
            ProductId:  Guid.NewGuid(),
            Quantity:   3,
            IsIncrease: true,
            Reason:     "Annual stock count correction");

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidIncreaseCommand_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_ValidDecreaseCommand_NoErrors()
        => _validator.TestValidate(ValidCommand() with { IsIncrease = false })
            .ShouldNotHaveAnyValidationErrors();

    // ── ProductId ─────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_EmptyProductId_FailsOnProductId()
        => _validator.TestValidate(ValidCommand() with { ProductId = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.ProductId);

    // ── Quantity ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ZeroOrNegativeQuantity_FailsOnQuantity(int quantity)
        => _validator.TestValidate(ValidCommand() with { Quantity = quantity })
            .ShouldHaveValidationErrorFor(x => x.Quantity);

    [Fact]
    public void Validate_QuantityOne_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Quantity = 1 })
            .ShouldNotHaveAnyValidationErrors();

    // ── Reason ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceReason_FailsOnReason(string reason)
        => _validator.TestValidate(ValidCommand() with { Reason = reason })
            .ShouldHaveValidationErrorFor(x => x.Reason);

    [Fact]
    public void Validate_ReasonExceedsMaxLength_FailsOnReason()
        => _validator.TestValidate(
                ValidCommand() with { Reason = new string('X', StockAdjustmentValidator.MaxReasonLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Reason);

    [Fact]
    public void Validate_ReasonAtMaxLength_NoErrors()
        => _validator.TestValidate(
                ValidCommand() with { Reason = new string('X', StockAdjustmentValidator.MaxReasonLength) })
            .ShouldNotHaveAnyValidationErrors();
}
