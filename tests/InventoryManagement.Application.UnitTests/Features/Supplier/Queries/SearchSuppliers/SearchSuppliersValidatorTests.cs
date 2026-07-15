using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Supplier.Search;

namespace InventoryManagement.Application.UnitTests.Features.Supplier.Queries.SearchSuppliers;

/// <summary>
/// Unit tests for <see cref="SearchSuppliersValidator"/>.
/// The validator has no external dependencies and is constructed directly.
/// </summary>
public sealed class SearchSuppliersValidatorTests
{
    private readonly SearchSuppliersValidator _validator = new();

    private static SearchSuppliersQuery ValidQuery() =>
        new(Keyword: "acme", PageNumber: 1, PageSize: 20);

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
    public void Validate_EmptyOrWhitespaceOrNullKeyword_FailsOnKeyword(string? keyword)
        => _validator.TestValidate(ValidQuery() with { Keyword = keyword! })
            .ShouldHaveValidationErrorFor(x => x.Keyword);

    [Fact]
    public void Validate_KeywordExceedsMaxLength_FailsOnKeyword()
        => _validator.TestValidate(ValidQuery() with { Keyword = new string('A', SearchSuppliersValidator.MaxKeywordLength + 1) })
            .ShouldHaveValidationErrorFor(x => x.Keyword);

    // ── PageNumber ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageNumberLessThanOne_FailsOnPageNumber(int pageNumber)
        => _validator.TestValidate(ValidQuery() with { PageNumber = pageNumber })
            .ShouldHaveValidationErrorFor(x => x.PageNumber);

    // ── PageSize ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageSizeLessThanOne_FailsOnPageSize(int pageSize)
        => _validator.TestValidate(ValidQuery() with { PageSize = pageSize })
            .ShouldHaveValidationErrorFor(x => x.PageSize);

    [Fact]
    public void Validate_PageSizeExceedsMax_FailsOnPageSize()
        => _validator.TestValidate(ValidQuery() with { PageSize = SearchSuppliersValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
