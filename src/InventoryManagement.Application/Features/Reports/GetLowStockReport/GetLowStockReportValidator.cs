using FluentValidation;

namespace InventoryManagement.Application.Features.Reports.GetLowStockReport;

/// <summary>Validates pagination parameters for <see cref="GetLowStockReportQuery"/>.</summary>
public sealed class GetLowStockReportValidator : AbstractValidator<GetLowStockReportQuery>
{
    public const int MinPageNumber = 1;
    public const int MinPageSize   = 1;
    public const int MaxPageSize   = 100;

    public GetLowStockReportValidator()
    {
        RuleFor(x => x.PageNumber)
            .GreaterThanOrEqualTo(MinPageNumber)
            .WithMessage($"Page number must be at least {MinPageNumber}.");

        RuleFor(x => x.PageSize)
            .GreaterThanOrEqualTo(MinPageSize)
            .WithMessage($"Page size must be at least {MinPageSize}.")
            .LessThanOrEqualTo(MaxPageSize)
            .WithMessage($"Page size must not exceed {MaxPageSize}.");
    }
}
