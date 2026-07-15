using FluentValidation;
using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Application.Features.Reports.GetProductReport;

/// <summary>Validates filter and pagination parameters for <see cref="GetProductReportQuery"/>.</summary>
public sealed class GetProductReportValidator : AbstractValidator<GetProductReportQuery>
{
    public const int MinPageNumber = 1;
    public const int MinPageSize   = 1;
    public const int MaxPageSize   = 100;

    public GetProductReportValidator()
    {
        RuleFor(x => x.PageNumber)
            .GreaterThanOrEqualTo(MinPageNumber)
            .WithMessage($"Page number must be at least {MinPageNumber}.");

        RuleFor(x => x.PageSize)
            .GreaterThanOrEqualTo(MinPageSize)
            .WithMessage($"Page size must be at least {MinPageSize}.")
            .LessThanOrEqualTo(MaxPageSize)
            .WithMessage($"Page size must not exceed {MaxPageSize}.");

        RuleFor(x => x.Search)
            .MaximumLength(200)
            .WithMessage("Search term must not exceed 200 characters.")
            .When(x => x.Search is not null);

        RuleFor(x => x.Status)
            .Must(s => s is null || Enum.TryParse<ProductStatus>(s, ignoreCase: true, out _))
            .WithMessage($"Status must be one of: {string.Join(", ", Enum.GetNames<ProductStatus>())}.")
            .When(x => x.Status is not null);
    }
}
