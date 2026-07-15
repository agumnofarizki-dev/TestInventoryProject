using FluentValidation;

namespace InventoryManagement.Application.Features.Inventory.StockOut;

/// <summary>Validates <see cref="StockOutCommand"/> inputs before the handler runs.</summary>
public sealed class StockOutValidator : AbstractValidator<StockOutCommand>
{
    public const int MaxReferenceLength = 100;
    public const int MaxNotesLength     = 2000;

    public StockOutValidator()
    {
        RuleFor(x => x.ProductId)
            .NotEmpty()
            .WithMessage("Product ID is required.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0)
            .WithMessage("Quantity must be greater than zero.");

        RuleFor(x => x.ReferenceNumber)
            .MaximumLength(MaxReferenceLength)
            .When(x => x.ReferenceNumber is not null)
            .WithMessage($"Reference number must not exceed {MaxReferenceLength} characters.");

        RuleFor(x => x.Notes)
            .MaximumLength(MaxNotesLength)
            .When(x => x.Notes is not null)
            .WithMessage($"Notes must not exceed {MaxNotesLength} characters.");
    }
}
