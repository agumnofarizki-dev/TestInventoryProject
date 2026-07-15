using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Reports.GetLowStockReport;

namespace InventoryManagement.Application.UnitTests.Features.Reports.Queries.GetLowStockReport;

/// <summary>Unit tests for <see cref="GetLowStockReportValidator"/>.</summary>
public sealed class GetLowStockReportValidatorTests
{
    private readonly GetLowStockReportValidator _validator = new();

    private static GetLowStockReportQuery ValidQuery() =>
        new(CategoryId: null, SupplierId: null, PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NoFilters_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithCategoryAndSupplierFilter_NoErrors()
        => _validator.TestValidate(ValidQuery() with
            {
                CategoryId = Guid.NewGuid(),
                SupplierId = Guid.NewGuid()
            })
            .ShouldNotHaveAnyValidationErrors();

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
        => _validator.TestValidate(ValidQuery() with { PageSize = GetLowStockReportValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
