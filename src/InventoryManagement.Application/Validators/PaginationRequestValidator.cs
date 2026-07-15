using FluentValidation;
using InventoryManagement.Application.Common;

namespace InventoryManagement.Application.Validators;

/// <summary>
/// Sample validator that verifies the FluentValidation assembly scan is
/// working correctly. Also serves as the reusable base validator for every
/// paginated list query in the Application layer.
///
/// Discovered automatically by <c>services.AddValidatorsFromAssembly(assembly)</c>
/// in <c>DependencyInjection.AddApplication()</c> and injected into the MediatR
/// pipeline via <c>ValidationBehavior&lt;TRequest, TResponse&gt;</c>.
///
/// Pagination constraints:
///   Page     ≥ 1
///   PageSize ∈ [1, 100]
/// </summary>
public sealed class PaginationRequestValidator : AbstractValidator<PaginationRequest>
{
    public PaginationRequestValidator()
    {
        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1)
            .WithMessage("Page must be greater than or equal to 1.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("PageSize must be between 1 and 100.");
    }
}
