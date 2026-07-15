using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;

namespace InventoryManagement.Application.UnitTests.Features.Reports.Queries.GetInventoryMovementReport;

/// <summary>Unit tests for <see cref="GetInventoryMovementReportValidator"/>.</summary>
public sealed class GetInventoryMovementReportValidatorTests
{
    private readonly GetInventoryMovementReportValidator _validator = new();

    private static GetInventoryMovementReportQuery ValidQuery() =>
        new(ProductId: null, SupplierId: null, TransactionType: null, DateFrom: null, DateTo: null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_NoFilters_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    // ── TransactionType ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("StockIn")]
    [InlineData("StockOut")]
    [InlineData("stockin")]
    [InlineData("STOCKOUT")]
    public void Validate_ValidTransactionType_NoErrors(string type)
        => _validator.TestValidate(ValidQuery() with { TransactionType = type })
            .ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("Invalid")]
    [InlineData("Adjustment")]
    [InlineData("")]
    public void Validate_InvalidTransactionType_HasErrors(string type)
    {
        var result = _validator.TestValidate(ValidQuery() with { TransactionType = type });
        result.Errors.Should().NotBeEmpty();
    }

    // ── Date range ────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_DateFromBeforeDateTo_NoErrors()
    {
        var query = ValidQuery() with
        {
            DateFrom = DateTime.UtcNow.AddDays(-7),
            DateTo   = DateTime.UtcNow
        };
        _validator.TestValidate(query).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_DateFromEqualDateTo_NoErrors()
    {
        var now   = DateTime.UtcNow;
        var query = ValidQuery() with { DateFrom = now, DateTo = now };
        _validator.TestValidate(query).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_DateFromAfterDateTo_HasErrors()
    {
        var query = ValidQuery() with
        {
            DateFrom = DateTime.UtcNow,
            DateTo   = DateTime.UtcNow.AddDays(-1)
        };
        var result = _validator.TestValidate(query);
        result.Errors.Should().NotBeEmpty();
    }

    [Fact]
    public void Validate_OnlyDateFrom_NoErrors()
        => _validator.TestValidate(ValidQuery() with { DateFrom = DateTime.UtcNow.AddDays(-1) })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_OnlyDateTo_NoErrors()
        => _validator.TestValidate(ValidQuery() with { DateTo = DateTime.UtcNow })
            .ShouldNotHaveAnyValidationErrors();
}
