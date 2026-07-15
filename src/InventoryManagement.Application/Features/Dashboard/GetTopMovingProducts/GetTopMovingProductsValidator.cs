using FluentValidation;

namespace InventoryManagement.Application.Features.Dashboard.GetTopMovingProducts;

/// <summary>Validates parameters for <see cref="GetTopMovingProductsQuery"/>.</summary>
public sealed class GetTopMovingProductsValidator : AbstractValidator<GetTopMovingProductsQuery>
{
    public const int MinTopN = 1;
    public const int MaxTopN = 50;

    public GetTopMovingProductsValidator()
    {
        RuleFor(x => x.TopN)
            .GreaterThanOrEqualTo(MinTopN)
            .WithMessage($"TopN must be at least {MinTopN}.")
            .LessThanOrEqualTo(MaxTopN)
            .WithMessage($"TopN must not exceed {MaxTopN}.");

        RuleFor(x => x)
            .Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo)
            .WithMessage("DateFrom must be earlier than or equal to DateTo.")
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue);
    }
}
