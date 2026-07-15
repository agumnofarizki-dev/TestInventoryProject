using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Inventory.StockIn;

namespace InventoryManagement.Application.UnitTests.Features.Inventory.Commands.StockIn;

/// <summary>Unit tests for <see cref="StockInValidator"/>.</summary>
public sealed class StockInCommandValidatorTests
{
    private readonly StockInValidator _validator = new();

    private static StockInCommand ValidCommand() =>
        new(
            ProductId:       Guid.NewGuid(),
            Quantity:        10,
            SupplierId:      null,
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
            SupplierId      = Guid.NewGuid(),
            ReferenceNumber = "PO-12345",
            Notes           = "Regular restocking"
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
    [InlineData(-100)]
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
                ValidCommand() with { ReferenceNumber = new string('R', StockInValidator.MaxReferenceLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.ReferenceNumber);

    [Fact]
    public void Validate_ReferenceNumberAtMaxLength_NoErrors()
        => _validator.TestValidate(
                ValidCommand() with { ReferenceNumber = new string('R', StockInValidator.MaxReferenceLength) })
            .ShouldNotHaveAnyValidationErrors();

    // ── Notes ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NotesExceedMaxLength_FailsOnNotes()
        => _validator.TestValidate(
                ValidCommand() with { Notes = new string('N', StockInValidator.MaxNotesLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Notes);

    [Fact]
    public void Validate_NotesAtMaxLength_NoErrors()
        => _validator.TestValidate(
                ValidCommand() with { Notes = new string('N', StockInValidator.MaxNotesLength) })
            .ShouldNotHaveAnyValidationErrors();
}
