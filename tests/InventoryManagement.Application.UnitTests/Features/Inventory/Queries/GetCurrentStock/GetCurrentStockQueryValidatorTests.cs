using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Inventory.GetCurrentStock;

namespace InventoryManagement.Application.UnitTests.Features.Inventory.Queries.GetCurrentStock;

/// <summary>Unit tests for <see cref="GetCurrentStockValidator"/>.</summary>
public sealed class GetCurrentStockQueryValidatorTests
{
    private readonly GetCurrentStockValidator _validator = new();

    private static GetCurrentStockQuery ValidQuery() => new(PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DefaultPagination_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_MaxPageSize_NoErrors()
        => _validator.TestValidate(ValidQuery() with { PageSize = GetCurrentStockValidator.MaxPageSize })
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
        => _validator.TestValidate(ValidQuery() with { PageSize = GetCurrentStockValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
