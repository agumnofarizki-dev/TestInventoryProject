using FluentValidation;

namespace InventoryManagement.Application.Features.Product.Search;

/// <summary>
/// Validates <see cref="SearchProductsQuery"/> before the handler executes.
///
/// <para>
/// Discovered automatically by <c>services.AddValidatorsFromAssembly()</c> and
/// invoked by <c>ValidationBehavior</c> in the MediatR pipeline.
/// Invalid requests return <c>Result.Failure(Error.Validation(...))</c> before
/// any database I/O occurs.
/// </para>
/// </summary>
public sealed class SearchProductsValidator : AbstractValidator<SearchProductsQuery>
{
    public const int MinKeywordLength = 1;
    public const int MaxKeywordLength = 200;
    public const int MinPageNumber    = 1;
    public const int MinPageSize      = 1;
    public const int MaxPageSize      = 100;

    public SearchProductsValidator()
    {
        // Must() covers null, empty string, and whitespace-only in one rule.
        // string.IsNullOrWhiteSpace handles all three cases, so no separate
        // NotNull/NotEmpty chain is required.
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
