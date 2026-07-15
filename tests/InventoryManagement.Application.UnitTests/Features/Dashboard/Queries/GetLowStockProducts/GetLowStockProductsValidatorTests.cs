using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Dashboard.GetLowStockProducts;

namespace InventoryManagement.Application.UnitTests.Features.Dashboard.Queries.GetLowStockProducts;

/// <summary>Unit tests for <see cref="GetLowStockProductsValidator"/>.</summary>
public sealed class GetLowStockProductsValidatorTests
{
    private readonly GetLowStockProductsValidator _validator = new();

    private static GetLowStockProductsQuery ValidQuery() => new(PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DefaultPagination_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_MaxPageSize_NoErrors()
        => _validator.TestValidate(ValidQuery() with { PageSize = GetLowStockProductsValidator.MaxPageSize })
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
        => _validator.TestValidate(ValidQuery() with { PageSize = GetLowStockProductsValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
