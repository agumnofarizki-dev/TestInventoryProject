using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Reports.GetProductReport;

namespace InventoryManagement.Application.UnitTests.Features.Reports.Queries.GetProductReport;

/// <summary>Unit tests for <see cref="GetProductReportValidator"/>.</summary>
public sealed class GetProductReportValidatorTests
{
    private readonly GetProductReportValidator _validator = new();

    private static GetProductReportQuery ValidQuery() =>
        new(Search: null, CategoryId: null, SupplierId: null, Status: null, PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NoFilters_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("Active")]
    [InlineData("Inactive")]
    [InlineData("Discontinued")]
    [InlineData("active")]
    [InlineData("INACTIVE")]
    public void Validate_ValidStatus_NoErrors(string status)
        => _validator.TestValidate(ValidQuery() with { Status = status })
            .ShouldNotHaveAnyValidationErrors();

    // ── Status ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("Unknown")]
    [InlineData("deleted")]
    [InlineData("archived")]
    public void Validate_InvalidStatus_FailsOnStatus(string status)
        => _validator.TestValidate(ValidQuery() with { Status = status })
            .ShouldHaveValidationErrorFor(x => x.Status);

    // ── Search ────────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_SearchWithin200Chars_NoErrors()
        => _validator.TestValidate(ValidQuery() with { Search = new string('a', 200) })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_SearchExceeds200Chars_FailsOnSearch()
        => _validator.TestValidate(ValidQuery() with { Search = new string('a', 201) })
            .ShouldHaveValidationErrorFor(x => x.Search);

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
        => _validator.TestValidate(ValidQuery() with { PageSize = GetProductReportValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
