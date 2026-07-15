using FluentValidation;

namespace InventoryManagement.Application.Features.Product.GetProducts;

/// <summary>
/// Validates pagination parameters for <see cref="GetProductsQuery"/>.
///
/// <para>
/// Guards against values that would produce illegal EF Core operations
/// (<c>Skip(-n)</c> for <c>pageNumber &lt;= 0</c>) or pathological responses
/// (<c>pageSize</c> of zero or an arbitrarily large number that defeats pagination).
/// </para>
///
/// <para>
/// Discovered automatically by <c>services.AddValidatorsFromAssembly()</c> in
/// <c>DependencyInjection.AddApplication()</c> and invoked by
/// <c>ValidationBehavior</c> before the handler executes.
/// </para>
/// </summary>
public sealed class GetProductsValidator : AbstractValidator<GetProductsQuery>
{
    public const int MinPageNumber = 1;
    public const int MinPageSize   = 1;
    public const int MaxPageSize   = 100;

    public GetProductsValidator()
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
