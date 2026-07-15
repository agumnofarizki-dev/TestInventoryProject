using FluentValidation;

namespace InventoryManagement.Application.Features.Dashboard.GetInventoryMovement;

/// <summary>Validates parameters for <see cref="GetInventoryMovementQuery"/>.</summary>
public sealed class GetInventoryMovementValidator : AbstractValidator<GetInventoryMovementQuery>
{
    public static readonly IReadOnlyList<string> ValidPeriods =
        new[] { "Daily", "Weekly", "Monthly" };

    public GetInventoryMovementValidator()
    {
        RuleFor(x => x.Period)
            .NotEmpty()
            .WithMessage("Period is required.")
            .Must(p => ValidPeriods.Contains(p, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Period must be one of: {string.Join(", ", ValidPeriods)}.");

        RuleFor(x => x)
            .Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo)
            .WithMessage("DateFrom must be earlier than or equal to DateTo.")
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue);
    }
}
