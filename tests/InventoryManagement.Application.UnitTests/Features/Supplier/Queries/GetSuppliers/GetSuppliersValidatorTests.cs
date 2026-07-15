using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Supplier.GetSuppliers;

namespace InventoryManagement.Application.UnitTests.Features.Supplier.Queries.GetSuppliers;

/// <summary>
/// Unit tests for <see cref="GetSuppliersValidator"/>.
/// The validator has no external dependencies and is constructed directly.
/// </summary>
public sealed class GetSuppliersValidatorTests
{
    private readonly GetSuppliersValidator _validator = new();

    private static GetSuppliersQuery ValidQuery() => new(PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DefaultPagination_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_MaxPageSize_NoErrors()
        => _validator.TestValidate(ValidQuery() with { PageSize = GetSuppliersValidator.MaxPageSize })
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
        => _validator.TestValidate(ValidQuery() with { PageSize = GetSuppliersValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
