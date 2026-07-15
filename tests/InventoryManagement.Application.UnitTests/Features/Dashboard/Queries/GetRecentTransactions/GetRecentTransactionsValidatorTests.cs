using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;

namespace InventoryManagement.Application.UnitTests.Features.Dashboard.Queries.GetRecentTransactions;

/// <summary>Unit tests for <see cref="GetRecentTransactionsValidator"/>.</summary>
public sealed class GetRecentTransactionsValidatorTests
{
    private readonly GetRecentTransactionsValidator _validator = new();

    private static GetRecentTransactionsQuery ValidQuery() => new(PageNumber: 1, PageSize: 10);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DefaultPagination_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_MaxPageSize_NoErrors()
        => _validator.TestValidate(ValidQuery() with { PageSize = GetRecentTransactionsValidator.MaxPageSize })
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
        => _validator.TestValidate(ValidQuery() with { PageSize = GetRecentTransactionsValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
