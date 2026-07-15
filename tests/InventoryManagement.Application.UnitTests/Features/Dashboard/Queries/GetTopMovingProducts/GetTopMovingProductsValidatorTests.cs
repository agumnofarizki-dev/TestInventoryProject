using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;

namespace InventoryManagement.Application.UnitTests.Features.Dashboard.Queries.GetTopMovingProducts;

/// <summary>Unit tests for <see cref="GetTopMovingProductsValidator"/>.</summary>
public sealed class GetTopMovingProductsValidatorTests
{
    private readonly GetTopMovingProductsValidator _validator = new();

    private static GetTopMovingProductsQuery ValidQuery() =>
        new(TopN: 10, DateFrom: null, DateTo: null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_Top10_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_Top20_NoErrors()
        => _validator.TestValidate(ValidQuery() with { TopN = 20 })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_MaxTopN_NoErrors()
        => _validator.TestValidate(ValidQuery() with { TopN = GetTopMovingProductsValidator.MaxTopN })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithValidDateRange_NoErrors()
    {
        var from = DateTime.UtcNow.AddDays(-7);
        var to   = DateTime.UtcNow;
        _validator.TestValidate(ValidQuery() with { DateFrom = from, DateTo = to })
            .ShouldNotHaveAnyValidationErrors();
    }

    // ── TopN ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ZeroOrNegativeTopN_FailsOnTopN(int topN)
        => _validator.TestValidate(ValidQuery() with { TopN = topN })
            .ShouldHaveValidationErrorFor(x => x.TopN);

    [Fact]
    public void Validate_TopNExceedsMax_FailsOnTopN()
        => _validator.TestValidate(ValidQuery() with { TopN = GetTopMovingProductsValidator.MaxTopN + 1 })
            .ShouldHaveValidationErrorFor(x => x.TopN);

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
}
