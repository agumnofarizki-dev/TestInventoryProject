using FluentValidation;

namespace InventoryManagement.Application.Features.Supplier.Create;

/// <summary>
/// FluentValidation validator for <see cref="CreateSupplierCommand"/>.
/// Input-only validation — no I/O. Name and email uniqueness are enforced in the handler.
/// </summary>
public sealed class CreateSupplierValidator : AbstractValidator<CreateSupplierCommand>
{
    public const int MaxNameLength          = 200;
    public const int MaxEmailLength         = 254;
    public const int MaxContactPersonLength = 255;

    public CreateSupplierValidator()
    {
        RuleFor(x => x.Name)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Supplier name is required.")
            .MaximumLength(MaxNameLength)
                .WithMessage($"Supplier name must not exceed {MaxNameLength} characters.");

        RuleFor(x => x.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Email is required.")
            .MaximumLength(MaxEmailLength)
                .WithMessage($"Email must not exceed {MaxEmailLength} characters.")
            .EmailAddress()
                .WithMessage("Email must be a valid email address.");

        RuleFor(x => x.Phone)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Phone must not be empty when provided.")
            .When(x => x.Phone is not null);

        RuleFor(x => x.AddressStreet)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Street must not be empty when provided.")
            .When(x => x.AddressStreet is not null);

        RuleFor(x => x.ContactPerson)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Contact person must not be empty when provided.")
            .MaximumLength(MaxContactPersonLength)
                .WithMessage($"Contact person must not exceed {MaxContactPersonLength} characters.")
            .When(x => x.ContactPerson is not null);

        RuleFor(x => x.Notes)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
                .WithMessage("Notes must not be empty when provided.")
            .When(x => x.Notes is not null);
    }
}
