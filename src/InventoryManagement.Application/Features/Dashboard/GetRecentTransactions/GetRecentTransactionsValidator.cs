using FluentValidation;

namespace InventoryManagement.Application.Features.Dashboard.GetRecentTransactions;

/// <summary>Validates pagination parameters for <see cref="GetRecentTransactionsQuery"/>.</summary>
public sealed class GetRecentTransactionsValidator : AbstractValidator<GetRecentTransactionsQuery>
{
    public const int MinPageNumber = 1;
    public const int MinPageSize   = 1;
    public const int MaxPageSize   = 100;

    public GetRecentTransactionsValidator()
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
