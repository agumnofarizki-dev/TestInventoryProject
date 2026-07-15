using FluentValidation;

namespace InventoryManagement.Application.Features.Reports.GetInventoryMovementReport;

/// <summary>Validates optional filter parameters for <see cref="GetInventoryMovementReportQuery"/>.</summary>
public sealed class GetInventoryMovementReportValidator
    : AbstractValidator<GetInventoryMovementReportQuery>
{
    public static readonly IReadOnlyList<string> ValidTransactionTypes =
        new[] { "StockIn", "StockOut" };

    public GetInventoryMovementReportValidator()
    {
        RuleFor(x => x.TransactionType)
            .Must(t => t is null ||
                       ValidTransactionTypes.Contains(t, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"TransactionType must be one of: {string.Join(", ", ValidTransactionTypes)}.")
            .When(x => x.TransactionType is not null);

        RuleFor(x => x)
            .Must(x => x.DateFrom is null || x.DateTo is null || x.DateFrom <= x.DateTo)
            .WithMessage("DateFrom must be earlier than or equal to DateTo.")
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue);
    }
}
