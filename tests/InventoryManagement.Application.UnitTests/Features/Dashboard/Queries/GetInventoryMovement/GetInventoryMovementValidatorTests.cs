using FluentValidation.TestHelper;
using InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;

namespace InventoryManagement.Application.UnitTests.Features.Dashboard.Queries.GetInventoryMovement;

/// <summary>Unit tests for <see cref="GetInventoryMovementValidator"/>.</summary>
public sealed class GetInventoryMovementValidatorTests
{
    private readonly GetInventoryMovementValidator _validator = new();

    private static GetInventoryMovementQuery ValidQuery() =>
        new(Period: "Monthly", DateFrom: null, DateTo: null);

    // ── Baseline ──────────────────────────────────────────────────────────────

    [Fact]
    public void Validate_MonthlyPeriod_NoErrors()
        => _validator.TestValidate(ValidQuery())
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_DailyPeriod_NoErrors()
        => _validator.TestValidate(ValidQuery() with { Period = "Daily" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WeeklyPeriod_NoErrors()
        => _validator.TestValidate(ValidQuery() with { Period = "Weekly" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_PeriodCaseInsensitive_NoErrors()
        => _validator.TestValidate(ValidQuery() with { Period = "daily" })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Validate_WithValidDateRange_NoErrors()
    {
        var from = DateTime.UtcNow.AddDays(-30);
        var to   = DateTime.UtcNow;
        _validator.TestValidate(ValidQuery() with { DateFrom = from, DateTo = to })
            .ShouldNotHaveAnyValidationErrors();
    }

    // ── Period ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyPeriod_FailsOnPeriod(string period)
        => _validator.TestValidate(ValidQuery() with { Period = period })
            .ShouldHaveValidationErrorFor(x => x.Period);

    [Fact]
    public void Validate_InvalidPeriod_FailsOnPeriod()
        => _validator.TestValidate(ValidQuery() with { Period = "Yearly" })
            .ShouldHaveValidationErrorFor(x => x.Period);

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
