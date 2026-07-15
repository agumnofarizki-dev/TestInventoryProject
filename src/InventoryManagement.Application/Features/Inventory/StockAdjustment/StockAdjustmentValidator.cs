using FluentValidation;

namespace InventoryManagement.Application.Features.Inventory.StockAdjustment;

/// <summary>Validates <see cref="StockAdjustmentCommand"/> inputs before the handler runs.</summary>
public sealed class StockAdjustmentValidator : AbstractValidator<StockAdjustmentCommand>
{
    public const int MaxReasonLength = 500;

    public StockAdjustmentValidator()
    {
        RuleFor(x => x.ProductId)
            .NotEmpty()
            .WithMessage("Product ID is required.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0)
            .WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.Reason)
            .NotEmpty()
            .WithMessage("A reason is required for stock adjustments.")
            .MaximumLength(MaxReasonLength)
            .WithMessage($"Reason must not exceed {MaxReasonLength} characters.");
    }
}
