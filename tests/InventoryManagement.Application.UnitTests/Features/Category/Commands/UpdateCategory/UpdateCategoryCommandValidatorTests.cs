using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Category.Update;
using Xunit;

namespace InventoryManagement.Application.UnitTests.Features.Category.Commands.UpdateCategory;

/// <summary>Unit tests for <see cref="UpdateCategoryValidator"/>.</summary>
public sealed class UpdateCategoryCommandValidatorTests
{
    private readonly UpdateCategoryValidator _validator = new();

    private static UpdateCategoryCommand ValidCommand() =>
        new(Id: Guid.NewGuid(), Name: "Electronics", Description: null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidCommand_NoErrors()
        => _validator.TestValidate(ValidCommand())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_NullDescription_NoErrors()
        => _validator.TestValidate(ValidCommand() with { Description = null })
            .ShouldNotHaveAnyValidationErrors();

    // ── Id ────────────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_EmptyId_FailsOnId()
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
        => _validator.TestValidate(ValidCommand() with { Name = new string('A', UpdateCategoryValidator.MaxNameLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Name);

    // ── Description ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceDescriptionWhenProvided_FailsOnDescription(string description)
        => _validator.TestValidate(ValidCommand() with { Description = description })
            .ShouldHaveValidationErrorFor(x => x.Description);

    [Fact]
    public void Validate_DescriptionExceedsMaxLength_FailsOnDescription()
        => _validator.TestValidate(ValidCommand() with { Description = new string('A', UpdateCategoryValidator.MaxDescriptionLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Description);
}
