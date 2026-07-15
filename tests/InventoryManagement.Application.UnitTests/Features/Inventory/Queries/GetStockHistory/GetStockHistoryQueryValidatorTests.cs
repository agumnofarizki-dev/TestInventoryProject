using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Inventory.GetStockHistory;

namespace InventoryManagement.Application.UnitTests.Features.Inventory.Queries.GetStockHistory;

/// <summary>Unit tests for <see cref="GetStockHistoryValidator"/>.</summary>
public sealed class GetStockHistoryQueryValidatorTests
{
    private readonly GetStockHistoryValidator _validator = new();

    private static GetStockHistoryQuery ValidQuery() =>
        new(ProductId: null, TransactionType: null, DateFrom: null, DateTo: null,
            PageNumber: 1, PageSize: 20);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NoFilters_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_StockInFilter_NoErrors()
        => _validator.TestValidate(ValidQuery() with { TransactionType = "StockIn" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_StockOutFilter_NoErrors()
        => _validator.TestValidate(ValidQuery() with { TransactionType = "StockOut" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_StockInFilterCaseInsensitive_NoErrors()
        => _validator.TestValidate(ValidQuery() with { TransactionType = "stockin" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_ValidDateRange_NoErrors()
    {
        var from = DateTime.UtcNow.AddDays(-7);
        var to   = DateTime.UtcNow;
        _validator.TestValidate(ValidQuery() with { DateFrom = from, DateTo = to })
            .ShouldNotHaveAnyValidationErrors();
    }

    // ── TransactionType ───────────────────────────────────────────────────────

    [Fact]
    public void Validate_InvalidTransactionType_FailsOnTransactionType()
        => _validator.TestValidate(ValidQuery() with { TransactionType = "Transfer" })
            .ShouldHaveValidationErrorFor(x => x.TransactionType);

    // ── Date range ────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DateFromAfterDateTo_FailsOnDateRange()
    {
        var from = DateTime.UtcNow;
        var to   = DateTime.UtcNow.AddDays(-1);
        var result = _validator.TestValidate(ValidQuery() with { DateFrom = from, DateTo = to });
        result.Errors.Should().NotBeEmpty();
    }

    [Fact]
    public void Validate_SameDateFromAndDateTo_NoErrors()
    {
        var date = DateTime.UtcNow;
        _validator.TestValidate(ValidQuery() with { DateFrom = date, DateTo = date })
            .ShouldNotHaveAnyValidationErrors();
    }

    // ── PageNumber ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_PageNumberLessThanOne_FailsOnPageNumber(int pageNumber)
        => _validator.TestValidate(ValidQuery() with { PageNumber = pageNumber })
            .ShouldHaveValidationErrorFor(x => x.PageNumber);

    // ── PageSize ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_PageSizeExceedsMax_FailsOnPageSize()
        => _validator.TestValidate(ValidQuery() with { PageSize = GetStockHistoryValidator.MaxPageSize + 1 })
            .ShouldHaveValidationErrorFor(x => x.PageSize);
}
