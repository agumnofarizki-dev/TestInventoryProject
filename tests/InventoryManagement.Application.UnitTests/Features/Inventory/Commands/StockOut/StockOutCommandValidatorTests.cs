using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Inventory.StockOut;

namespace InventoryManagement.Application.UnitTests.Features.Inventory.Commands.StockOut;

/// <summary>Unit tests for <see cref="StockOutValidator"/>.</summary>
public sealed class StockOutCommandValidatorTests
{
    private readonly StockOutValidator _validator = new();

    private static StockOutCommand ValidCommand() =>
        new(
            ProductId:       Guid.NewGuid(),
            Quantity:        5,
            ReferenceNumber: null,
            Notes:           null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidCommand_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithAllOptionalFields_NoErrors()
        => _validator.TestValidate(ValidCommand() with
        {
            ReferenceNumber = "SO-99999",
            Notes           = "Customer order dispatch"
        }).ShouldNotHaveAnyValidationErrors();

    // ── ProductId ─────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_EmptyProductId_FailsOnProductId()
        => _validator.TestValidate(ValidCommand() with { ProductId = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.ProductId);

    // ── Quantity ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-50)]
    public void Validate_ZeroOrNegativeQuantity_FailsOnQuantity(int quantity)
        => _validator.TestValidate(ValidCommand() with { Quantity = quantity })
            .ShouldHaveValidationErrorFor(x => x.Quantity);

    [Fact]
    public void Validate_QuantityOne_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Quantity = 1 })
            .ShouldNotHaveAnyValidationErrors();

    // ── ReferenceNumber ───────────────────────────────────────────────────────

    [Fact]
    public void Validate_ReferenceNumberExceedsMaxLength_FailsOnReferenceNumber()
        => _validator.TestValidate(
                ValidCommand() with { ReferenceNumber = new string('R', StockOutValidator.MaxReferenceLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.ReferenceNumber);

    [Fact]
    public void Validate_ReferenceNumberAtMaxLength_NoErrors()
        => _validator.TestValidate(
                ValidCommand() with { ReferenceNumber = new string('R', StockOutValidator.MaxReferenceLength) })
            .ShouldNotHaveAnyValidationErrors();

    // ── Notes ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NotesExceedMaxLength_FailsOnNotes()
        => _validator.TestValidate(
                ValidCommand() with { Notes = new string('N', StockOutValidator.MaxNotesLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Notes);
}
