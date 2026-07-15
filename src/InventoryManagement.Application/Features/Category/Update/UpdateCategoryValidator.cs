using FluentValidation;

namespace InventoryManagement.Application.Features.Category.Update;

/// <summary>
/// FluentValidation validator for <see cref="UpdateCategoryCommand"/>.
/// Input-only — name uniqueness and category existence are checked in the handler.
/// </summary>
public sealed class UpdateCategoryValidator : AbstractValidator<UpdateCategoryCommand>
{
    public const int MaxNameLength        = 100;
    public const int MaxDescriptionLength = 1_000;

    public UpdateCategoryValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Category Id is required.");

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
