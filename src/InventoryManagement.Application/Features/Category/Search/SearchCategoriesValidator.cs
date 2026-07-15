using FluentValidation;

namespace InventoryManagement.Application.Features.Category.Search;

/// <summary>Validates <see cref="SearchCategoriesQuery"/> — input only, no I/O.</summary>
public sealed class SearchCategoriesValidator : AbstractValidator<SearchCategoriesQuery>
{
    public const int MinKeywordLength = 1;
    public const int MaxKeywordLength = 200;
    public const int MinPageNumber    = 1;
    public const int MinPageSize      = 1;
    public const int MaxPageSize      = 100;

    public SearchCategoriesValidator()
    {
        RuleFor(x => x.Keyword)
            .Must(k => !string.IsNullOrWhiteSpace(k))
                .WithMessage("Search keyword must not be empty or whitespace.")
            .MaximumLength(MaxKeywordLength)
                .WithMessage($"Search keyword must not exceed {MaxKeywordLength} characters.");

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
