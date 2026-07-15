using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Category.GetCategories;
using Xunit;

namespace InventoryManagement.Application.UnitTests.Features.Category.Queries.GetCategories;

/// <summary>Unit tests for <see cref="GetCategoriesValidator"/>.</summary>
public sealed class GetCategoriesValidatorTests
{
    private readonly GetCategoriesValidator _validator = new();

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DefaultPagination_NoErrors()
        => _validator.TestValidate(new GetCategoriesQuery(1, 20))
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_MaxPageSize_NoErrors()
        => _validator.TestValidate(new GetCategoriesQuery(1, GetCategoriesValidator.MaxPageSize))
            .ShouldNotHaveAnyValidationErrors();

    // ── PageNumber ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageNumberBelowMin_FailsOnPageNumber(int pageNumber)
        => _validator.TestValidate(new GetCategoriesQuery(pageNumber, 20))
            .ShouldHaveValidationErrorFor(x => x.PageNumber);

    // ── PageSize ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageSizeBelowMin_FailsOnPageSize(int pageSize)
        => _validator.TestValidate(new GetCategoriesQuery(1, pageSize))
            .ShouldHaveValidationErrorFor(x => x.PageSize);

    [Fact]
    public void Validate_PageSizeExceedsMax_FailsOnPageSize()
        => _validator.TestValidate(new GetCategoriesQuery(1, GetCategoriesValidator.MaxPageSize + 1))
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
