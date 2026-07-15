using FluentValidation;

namespace InventoryManagement.Application.Features.Category.GetCategories;

/// <summary>Validates pagination parameters for <see cref="GetCategoriesQuery"/>.</summary>
public sealed class GetCategoriesValidator : AbstractValidator<GetCategoriesQuery>
{
    public const int MinPageNumber = 1;
    public const int MinPageSize   = 1;
    public const int MaxPageSize   = 100;

    public GetCategoriesValidator()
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
