using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Category.Search;
using Xunit;

namespace InventoryManagement.Application.UnitTests.Features.Category.Queries.SearchCategories;

/// <summary>Unit tests for <see cref="SearchCategoriesValidator"/>.</summary>
public sealed class SearchCategoriesValidatorTests
{
    private readonly SearchCategoriesValidator _validator = new();

    private static SearchCategoriesQuery ValidQuery(string keyword = "Electronics") =>
        new(keyword, PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_ValidQuery_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    // ── Keyword ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validate_EmptyOrWhitespaceKeyword_FailsOnKeyword(string? keyword)
        => _validator.TestValidate(ValidQuery(keyword!))
            .ShouldHaveValidationErrorFor(x => x.Keyword);

    [Fact]
    public void Validate_KeywordExceedsMaxLength_FailsOnKeyword()
        => _validator.TestValidate(ValidQuery(new string('A', SearchCategoriesValidator.MaxKeywordLength + 1)))
            .ShouldHaveValidationErrorFor(x => x.Keyword);

    // ── PageNumber ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageNumberBelowMin_FailsOnPageNumber(int pageNumber)
        => _validator.TestValidate(new SearchCategoriesQuery("cat", pageNumber, 20))
            .ShouldHaveValidationErrorFor(x => x.PageNumber);

    // ── PageSize ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageSizeBelowMin_FailsOnPageSize(int pageSize)
        => _validator.TestValidate(new SearchCategoriesQuery("cat", 1, pageSize))
            .ShouldHaveValidationErrorFor(x => x.PageSize);

    [Fact]
    public void Validate_PageSizeExceedsMax_FailsOnPageSize()
        => _validator.TestValidate(new SearchCategoriesQuery("cat", 1, SearchCategoriesValidator.MaxPageSize + 1))
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
