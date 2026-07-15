using FluentValidation;
using InventoryManagement.Domain.Enums;

namespace InventoryManagement.Application.Features.Inventory.GetStockHistory;

/// <summary>Validates parameters for <see cref="GetStockHistoryQuery"/>.</summary>
public sealed class GetStockHistoryValidator : AbstractValidator<GetStockHistoryQuery>
{
    public const int MinPageNumber = 1;
    public const int MinPageSize   = 1;
    public const int MaxPageSize   = 100;

    private static readonly IReadOnlyList<string> ValidTransactionTypes =
        Enum.GetNames<TransactionType>();

    public GetStockHistoryValidator()
    {
        RuleFor(x => x.PageNumber)
            .GreaterThanOrEqualTo(MinPageNumber)
            .WithMessage($"Page number must be at least {MinPageNumber}.");

        RuleFor(x => x.PageSize)
            .GreaterThanOrEqualTo(MinPageSize)
            .WithMessage($"Page size must be at least {MinPageSize}.")
            .LessThanOrEqualTo(MaxPageSize)
            .WithMessage($"Page size must not exceed {MaxPageSize}.");

        RuleFor(x => x.TransactionType)
            .Must(t => t is null || ValidTransactionTypes.Contains(t, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"TransactionType must be one of: {string.Join(", ", ValidTransactionTypes)}.")
            .When(x => x.TransactionType is not null);

        RuleFor(x => x)
            .Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo)
            .WithMessage("DateFrom must be earlier than or equal to DateTo.")
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue);
    }
}
