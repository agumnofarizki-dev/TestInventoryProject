using FluentValidation;

namespace InventoryManagement.Application.Features.Category.Create;

/// <summary>
/// FluentValidation validator for <see cref="CreateCategoryCommand"/>.
/// Input-only validation — no I/O. Name uniqueness is enforced in the handler.
/// </summary>
public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public const int MaxNameLength        = 100;
    public const int MaxDescriptionLength = 1_000;

    public CreateCategoryValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Category name is required.")
            .MaximumLength(MaxNameLength)
                .WithMessage($"Category name must not exceed {MaxNameLength} characters.");

        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Description must not be empty when provided.")
            .MaximumLength(MaxDescriptionLength)
                .WithMessage($"Description must not exceed {MaxDescriptionLength} characters.")
            .When(x => x.Description is not null);
    }
}
