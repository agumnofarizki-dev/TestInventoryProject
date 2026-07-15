using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Category.Create;
using Xunit;

namespace InventoryManagement.Application.UnitTests.Features.Category.Commands.CreateCategory;

/// <summary>
/// Unit tests for <see cref="CreateCategoryValidator"/>.
/// The validator has no external dependencies and is constructed directly.
/// </summary>
public sealed class CreateCategoryCommandValidatorTests
{
    private readonly CreateCategoryValidator _validator = new();

    private static CreateCategoryCommand ValidCommand() =>
        new(Name: "Electronics", Description: null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidCommand_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_NullDescription_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Description = null })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithDescription_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Description = "A valid description" })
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
        => _validator.TestValidate(ValidCommand() with { Name = new string('A', CreateCategoryValidator.MaxNameLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Name);

    [Fact]
    public void Validate_NameAtMaxLength_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Name = new string('A', CreateCategoryValidator.MaxNameLength) })
            .ShouldNotHaveAnyValidationErrors();

    // ── Description (optional; not empty when provided) ───────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceDescriptionWhenProvided_FailsOnDescription(string description)
        => _validator.TestValidate(ValidCommand() with { Description = description })
            .ShouldHaveValidationErrorFor(x => x.Description);

    [Fact]
    public void Validate_DescriptionExceedsMaxLength_FailsOnDescription()
        => _validator.TestValidate(ValidCommand() with { Description = new string('A', CreateCategoryValidator.MaxDescriptionLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Description);

    [Fact]
    public void Validate_DescriptionAtMaxLength_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Description = new string('A', CreateCategoryValidator.MaxDescriptionLength) })
            .ShouldNotHaveAnyValidationErrors();
}
