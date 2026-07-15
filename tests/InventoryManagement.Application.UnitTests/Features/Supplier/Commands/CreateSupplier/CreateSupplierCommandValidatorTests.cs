using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Supplier.Create;

namespace InventoryManagement.Application.UnitTests.Features.Supplier.Commands.CreateSupplier;

/// <summary>
/// Unit tests for <see cref="CreateSupplierValidator"/>.
/// The validator has no external dependencies and is constructed directly.
/// </summary>
public sealed class CreateSupplierCommandValidatorTests
{
    private readonly CreateSupplierValidator _validator = new();

    private static CreateSupplierCommand ValidCommand() =>
        new(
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
    public void Validate_AllOptionalFieldsNull_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithPhone_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Phone = "+628123456789" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithContactPerson_NoErrors()
        => _validator.TestValidate(ValidCommand() with { ContactPerson = "John Doe" })
            .ShouldNotHaveAnyValidationErrors();

    // ── Name ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceName_FailsOnName(string name)
        => _validator.TestValidate(ValidCommand() with { Name = name })
            .ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Validate_NameExceedsMaxLength_FailsOnName()
        => _validator.TestValidate(ValidCommand() with { Name = new string('A', CreateSupplierValidator.MaxNameLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Validate_NameAtMaxLength_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Name = new string('A', CreateSupplierValidator.MaxNameLength) })
            .ShouldNotHaveAnyValidationErrors();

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

    [Fact]
    public void Validate_ValidEmail_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Email = "supplier@example.com" })
            .ShouldNotHaveAnyValidationErrors();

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
    public void Validate_EmptyOrWhitespaceContactPersonWhenProvided_FailsOnContactPerson(string contactPerson)
        => _validator.TestValidate(ValidCommand() with { ContactPerson = contactPerson })
            .ShouldHaveValidationErrorFor(x => x.ContactPerson);

    [Fact]
    public void Validate_ContactPersonExceedsMaxLength_FailsOnContactPerson()
        => _validator.TestValidate(ValidCommand() with { ContactPerson = new string('A', CreateSupplierValidator.MaxContactPersonLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.ContactPerson);

    [Fact]
    public void Validate_ContactPersonAtMaxLength_NoErrors()
        => _validator.TestValidate(ValidCommand() with { ContactPerson = new string('A', CreateSupplierValidator.MaxContactPersonLength) })
            .ShouldNotHaveAnyValidationErrors();

    // ── Notes (optional; not empty when provided) ─────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceNotesWhenProvided_FailsOnNotes(string notes)
        => _validator.TestValidate(ValidCommand() with { Notes = notes })
            .ShouldHaveValidationErrorFor(x => x.Notes);
}
