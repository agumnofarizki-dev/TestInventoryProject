using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Supplier.Update;

namespace InventoryManagement.Application.UnitTests.Features.Supplier.Commands.UpdateSupplier;

/// <summary>
/// Unit tests for <see cref="UpdateSupplierValidator"/>.
/// The validator has no external dependencies and is constructed directly.
/// </summary>
public sealed class UpdateSupplierCommandValidatorTests
{
    private readonly UpdateSupplierValidator _validator = new();

    private static UpdateSupplierCommand ValidCommand() =>
        new(
            Id:               Guid.NewGuid(),
            Name:             "Acme Corp",
            Email:            "contact@acme.com",
            Phone:            null,
            AddressStreet:    null,
            AddressCity:      null,
            AddressState:     null,
            AddressPostalCode: null,
            AddressCountry:   null,
            ContactPerson:    null,
            Notes:            null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidCommand_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_NullOptionalFields_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    // ── Id ────────────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_EmptyGuidId_FailsOnId()
        => _validator.TestValidate(ValidCommand() with { Id = Guid.Empty })
            .ShouldHaveValidationErrorFor(x => x.Id);

    // ── Name ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceName_FailsOnName(string name)
        => _validator.TestValidate(ValidCommand() with { Name = name })
            .ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Validate_NameExceedsMaxLength_FailsOnName()
        => _validator.TestValidate(ValidCommand() with { Name = new string('A', UpdateSupplierValidator.MaxNameLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Name);

    // ── Email ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceEmail_FailsOnEmail(string email)
        => _validator.TestValidate(ValidCommand() with { Email = email })
            .ShouldHaveValidationErrorFor(x => x.Email);

    [Fact]
    public void Validate_InvalidEmailFormat_FailsOnEmail()
        => _validator.TestValidate(ValidCommand() with { Email = "not-an-email" })
            .ShouldHaveValidationErrorFor(x => x.Email);

    // ── Phone (optional; not empty when provided) ─────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespacePhoneWhenProvided_FailsOnPhone(string phone)
        => _validator.TestValidate(ValidCommand() with { Phone = phone })
            .ShouldHaveValidationErrorFor(x => x.Phone);

    // ── ContactPerson (optional; not empty when provided) ─────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceContactPersonWhenProvided_FailsOnContactPerson(string cp)
        => _validator.TestValidate(ValidCommand() with { ContactPerson = cp })
            .ShouldHaveValidationErrorFor(x => x.ContactPerson);

    [Fact]
    public void Validate_ContactPersonExceedsMaxLength_FailsOnContactPerson()
        => _validator.TestValidate(ValidCommand() with { ContactPerson = new string('A', UpdateSupplierValidator.MaxContactPersonLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.ContactPerson);
}
